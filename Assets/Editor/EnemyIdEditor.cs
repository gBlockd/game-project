using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Install in Assets/Editor. EnemyHealth.enemyId stays serialized on scene instances.
[InitializeOnLoad]
internal static class EnemyIdEditor
{
    private const string Menu = "Tools/Enemy IDs/";
    private static bool busy;

    // Prefer an existing owner over a new copy, even after hierarchy reordering.
    private static HashSet<EnemyHealth> known = new HashSet<EnemyHealth>();

    static EnemyIdEditor()
    {
        EditorApplication.hierarchyChanged += Refresh;
        EditorApplication.delayCall += Refresh;
        EditorSceneManager.sceneSaving += BeforeSave;
    }

    private static bool Editable(Scene scene)
    {
        return scene.IsValid() && scene.isLoaded &&
            !EditorSceneManager.IsPreviewScene(scene) &&
            (string.IsNullOrEmpty(scene.path) ||
             scene.path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<EnemyHealth> Enemies(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (EnemyHealth enemy in root.GetComponentsInChildren<EnemyHealth>(true))
            {
                if (enemy != null &&
                    (enemy.gameObject.hideFlags & HideFlags.DontSaveInEditor) == 0)
                    yield return enemy;
            }
    }

    private static void BeforeSave(Scene scene, string path)
    {
        if (Editable(scene) && path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            Refresh();
    }

    [MenuItem(Menu + "Assign IDs in Loaded Scenes")]
    private static void Refresh()
    {
        if (busy || EditorApplication.isPlayingOrWillChangePlaymode ||
            BuildPipeline.isBuildingPlayer || PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;

        busy = true;
        try
        {
            var existing = new List<EnemyHealth>();
            var added = new List<EnemyHealth>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!Editable(scene))
                    continue;

                foreach (EnemyHealth enemy in Enemies(scene))
                {
                    if (known.Contains(enemy))
                        existing.Add(enemy);
                    else
                        added.Add(enemy);
                }
            }

            existing.AddRange(added);
            var owners = new Dictionary<string, EnemyHealth>(StringComparer.Ordinal);
            foreach (EnemyHealth enemy in existing)
            {
                string id = enemy.enemyId;
                if (string.IsNullOrWhiteSpace(id))
                {
                    Assign(enemy);
                }
                else if (owners.TryGetValue(id, out EnemyHealth owner))
                {
                    // Never silently change a different room just because it was opened second.
                    if (owner.gameObject.scene != enemy.gameObject.scene)
                    {
                        Debug.LogError($"Enemy ID '{id}' occurs in both {Location(owner)} and " +
                            $"{Location(enemy)}. Regenerate the copy's ID from its Enemy Health menu.", enemy);
                        continue;
                    }

                    Assign(enemy);
                    Debug.LogWarning($"Duplicate enemy ID '{id}'. Kept {Location(owner)} and " +
                        $"assigned a new ID to {Location(enemy)}.", enemy);
                }
                owners[enemy.enemyId] = enemy;
            }
            known = new HashSet<EnemyHealth>(existing);
        }
        finally
        {
            busy = false;
        }
    }

    private static void Assign(EnemyHealth enemy)
    {
        Undo.RecordObject(enemy, "Assign enemy ID");
        enemy.enemyId = Guid.NewGuid().ToString("N");
        if (PrefabUtility.IsPartOfPrefabInstance(enemy))
            PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
        EditorSceneManager.MarkSceneDirty(enemy.gameObject.scene);
    }

    [MenuItem("CONTEXT/EnemyHealth/Regenerate Enemy ID")]
    private static void Regenerate(MenuCommand command)
    {
        var enemy = command.context as EnemyHealth;
        if (enemy == null || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorUtility.IsPersistent(enemy) || !Editable(enemy.gameObject.scene) ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;

        Assign(enemy);
    }

    private static string Location(EnemyHealth enemy)
    {
        Transform node = enemy.transform;
        string path = "";
        while (node != null)
        {
            path = "/" + node.name + "[" + node.GetSiblingIndex() + "]" + path;
            node = node.parent;
        }
        return enemy.gameObject.scene.path + path;
    }

    // Read loaded rooms in memory and open other scene assets only as previews.
    [MenuItem(Menu + "Audit All Scenes")]
    private static void Audit()
    {
        if (busy || EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("Exit Play Mode and Prefab Mode before auditing enemy IDs.");
            return;
        }

        busy = true;
        try
        {
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            int errors = 0;
            int count = 0;
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    continue;

                Scene scene = SceneManager.GetSceneByPath(path);
                bool preview = !scene.IsValid() || !scene.isLoaded;
                if (preview)
                    scene = EditorSceneManager.OpenPreviewScene(path);

                try
                {
                    if (!scene.IsValid() || !scene.isLoaded)
                        throw new InvalidOperationException("Could not inspect " + path);

                    foreach (EnemyHealth enemy in Enemies(scene))
                    {
                        count++;
                        string id = enemy.enemyId;
                        string location = Location(enemy);
                        if (string.IsNullOrWhiteSpace(id))
                        {
                            errors++;
                            Debug.LogError("Missing enemy ID at " + location);
                        }
                        else if (owners.TryGetValue(id, out string first))
                        {
                            errors++;
                            Debug.LogError($"Duplicate enemy ID '{id}' at {first} and {location}.");
                        }
                        else
                        {
                            owners.Add(id, location);
                        }
                    }
                }
                finally
                {
                    if (preview && scene.IsValid() && !EditorSceneManager.ClosePreviewScene(scene))
                        throw new InvalidOperationException("Could not close preview of " + path);
                }
            }

            Debug.Log($"Enemy ID audit checked {count} enemies and found {errors} issues.");
        }
        finally
        {
            busy = false;
        }
    }
}
