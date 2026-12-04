using UnityEngine;


/// allows an enemy to control when its contact damage is permitted

public interface IContactDamagePolicy
{
    bool CanDealContactDamage { get; }
}