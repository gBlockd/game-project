using System;
using System.IO;
using System.Text;
using UnityEngine;

public static class SaveSystem
{
    public const int CurrentSchemaVersion = 1;
    public enum LoadResult { Loaded, Missing, Failed }

    public static string GetSaveFilePath(int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath,
            "save_slot_" + slotIndex + ".json");
    }

    private static bool ExistsStrict(string path)
    {
        try
        {
            File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    public static bool SaveSlotExists(int slotIndex)
    {
        if (slotIndex <= 0)
            return false;
        try
        {
            string path = GetSaveFilePath(slotIndex);
            return ExistsStrict(path) || ExistsStrict(path + ".bak") ||
                ExistsStrict(path + ".tmp");
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cannot inspect slot {slotIndex}: {exception.Message}");
            return true;
        }
    }

    public static LoadResult TryLoadSlot(int slotIndex, out SaveSlotData data)
    {
        data = null;
        if (slotIndex <= 0)
            return LoadResult.Failed;

        try
        {
            string path = GetSaveFilePath(slotIndex);
            if (!ExistsStrict(path))
            {
                if (ExistsStrict(path + ".bak") || ExistsStrict(path + ".tmp"))
                    throw new IOException("Primary save is missing but recovery files exist.");
                return LoadResult.Missing;
            }

            string json = File.ReadAllText(path);

            SaveSlotData loaded = new SaveSlotData { maxHealth = 0 };
            JsonUtility.FromJsonOverwrite(json, loaded);
            Validate(loaded, slotIndex);
            loaded.EnsureListsExist();

            loaded.schemaVersion = CurrentSchemaVersion;
            data = loaded;
            return LoadResult.Loaded;
        }
        catch (Exception exception)
        {
            Debug.LogError($"Failed to load slot {slotIndex}: {exception.Message}");
            return LoadResult.Failed;
        }
    }

    private static void Validate(SaveSlotData data, int slotIndex)
    {
        if (data.schemaVersion < 0 || data.schemaVersion > CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported save version {data.schemaVersion}.");
        if (data.slotIndex != slotIndex || !data.isInUse || data.maxHealth <= 0 ||
            string.IsNullOrWhiteSpace(data.lastSavedUtc))
            throw new InvalidDataException("Required save data is missing or invalid.");
        if (data.hasInitialSpawn && (string.IsNullOrWhiteSpace(data.initialSpawnSceneName) ||
            !IsFinite(data.initialSpawnPosition)))
            throw new InvalidDataException("Initial spawn data is invalid.");
        if (data.hasCheckpoint && (string.IsNullOrWhiteSpace(data.checkpointSceneName) ||
            !IsFinite(data.checkpointPosition)))
            throw new InvalidDataException("Checkpoint data is invalid.");
    }

    private static bool IsFinite(Vector3 value)
    {
        return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public static bool TryCreateNewSlot(int slotIndex, string startScene,
        int maxHealth, out SaveSlotData data)
    {
        data = null;
        if (slotIndex <= 0 || string.IsNullOrWhiteSpace(startScene))
            return false;

        SaveSlotData candidate = new SaveSlotData
        {
            slotIndex = slotIndex,
            newGameStartSceneName = startScene,
            maxHealth = Mathf.Max(1, maxHealth)
        };
        if (!TryWrite(candidate, createNew: true))
            return false;
        data = candidate;
        return true;
    }

    public static bool TrySaveSlot(SaveSlotData data)
    {
        return TryWrite(data, createNew: false);
    }

    private static bool TryWrite(SaveSlotData data, bool createNew)
    {
        if (data == null || data.slotIndex <= 0)
            return false;

        string tempPath = null;
        bool ownsTemp = false;
        try
        {
            LoadResult existing = TryLoadSlot(data.slotIndex, out _);
            if (existing != (createNew ? LoadResult.Missing : LoadResult.Loaded))
                throw new IOException("Slot is not in the expected state; refusing to overwrite it.");

            if (data.schemaVersion < 0 || data.schemaVersion > CurrentSchemaVersion)
                throw new InvalidDataException("Cannot write an unsupported save version.");
            data.schemaVersion = CurrentSchemaVersion;
            data.isInUse = true;
            data.lastSavedUtc = DateTime.UtcNow.ToString("o");
            data.EnsureListsExist();
            Validate(data, data.slotIndex);

            string path = GetSaveFilePath(data.slotIndex);
            tempPath = path + ".tmp";
            Directory.CreateDirectory(Application.persistentDataPath);

            if (!createNew && ExistsStrict(tempPath))
            {
                File.Delete(tempPath);
            }

            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));

            using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                ownsTemp = true;
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (createNew)
                File.Move(tempPath, path);
            else
                File.Replace(tempPath, path, path + ".bak");

            ownsTemp = false;
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"Failed to save slot {data.slotIndex}: {exception.Message}");
            return false;
        }
        finally
        {
            if (ownsTemp)
            {
                try { File.Delete(tempPath); }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Could not clean up temporary save: {exception.Message}");
                }
            }
        }
    }

    public static bool TryDeleteSlot(int slotIndex)
    {
        if (slotIndex <= 0)
            return false;
        try
        {
            string path = GetSaveFilePath(slotIndex);
            DeleteIfPresent(path + ".tmp");
            DeleteIfPresent(path + ".bak");
            DeleteIfPresent(path);
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"Failed to delete slot {slotIndex}: {exception.Message}");
            return false;
        }
    }

    private static void DeleteIfPresent(string path)
    {
        if (ExistsStrict(path))
            File.Delete(path);
    }
}