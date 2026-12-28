using System;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public enum ItemId : byte
    {
        None, Potato, Cabbage, Beet, Meat, Flour,
        PotatoCut, CabbageCut, BeetCut, MeatCut, Dough,
        SnowBucket, Coal, Meal, Slop, SupplyCrate, CoalSack, AmmoBox
    }

    /// <summary>What a player is carrying, or what lies on a counter: an item type and how many.</summary>
    public struct ItemStack : INetworkSerializable, IEquatable<ItemStack>
    {
        public ItemId Id;
        public byte Count;

        public ItemStack(ItemId id, int count) { Id = count > 0 ? id : ItemId.None; Count = (byte)Mathf.Clamp(count, 0, 255); }
        public bool Empty => Id == ItemId.None || Count == 0;
        public static ItemStack None => default;
        public ItemStack Minus(int n) => new ItemStack(Id, Count - n);
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter { s.SerializeValue(ref Id); s.SerializeValue(ref Count); }
        public bool Equals(ItemStack o) => Id == o.Id && Count == o.Count;
        public override string ToString() => Empty ? "" : Count > 1 ? $"{Items.Name(Id)} x{Count}" : Items.Name(Id);
    }

    public static class Items
    {
        public const int Count = 18;

        public static string Name(ItemId id) => id switch
        {
            ItemId.Potato => "Potato", ItemId.Cabbage => "Cabbage", ItemId.Beet => "Beet",
            ItemId.Meat => "Tinned meat", ItemId.Flour => "Flour",
            ItemId.PotatoCut => "Chopped potato", ItemId.CabbageCut => "Chopped cabbage",
            ItemId.BeetCut => "Chopped beet", ItemId.MeatCut => "Sliced meat", ItemId.Dough => "Dough",
            ItemId.SnowBucket => "Bucket of snow", ItemId.Coal => "Coal", ItemId.Meal => "Hot meal",
            ItemId.Slop => "Burnt slop", ItemId.SupplyCrate => "Food crate", ItemId.CoalSack => "Coal sack",
            ItemId.AmmoBox => "Ammo box", _ => ""
        };

        public static int MaxCarry(ItemId id) => id switch
        {
            ItemId.Meal => 8, ItemId.Coal => 2,
            ItemId.SnowBucket or ItemId.Slop or ItemId.SupplyCrate or ItemId.CoalSack or ItemId.AmmoBox => 1,
            _ => 4
        };

        /// <summary>Raw to prepared. None when the item cannot be chopped.</summary>
        public static ItemId Chopped(ItemId id) => id switch
        {
            ItemId.Potato => ItemId.PotatoCut, ItemId.Cabbage => ItemId.CabbageCut,
            ItemId.Beet => ItemId.BeetCut, ItemId.Meat => ItemId.MeatCut, _ => ItemId.None
        };

        public static bool GoesInPot(ItemId id) => id >= ItemId.PotatoCut && id <= ItemId.MeatCut;

        /// <summary>Fire added per unit when thrown in the firebox. Anything burns, badly, in an emergency.</summary>
        public static float Fuel(ItemId id) => id switch
        {
            ItemId.None or ItemId.SnowBucket or ItemId.AmmoBox => 0f,
            ItemId.Coal => 20f, ItemId.CoalSack => 60f, ItemId.SupplyCrate => 14f, _ => 4f
        };
    }

    public enum WeaponId : byte { Ladle, Rifle, Smg, Faust }

    public struct WeaponInfo
    {
        public string Name; public float Damage, Interval, Range, Spread, Reload, ArmorFactor; public int Mag; public bool Auto;
        public static WeaponInfo Get(WeaponId id) => id switch
        {
            WeaponId.Rifle => new WeaponInfo { Name = "Rifle", Damage = 42, Interval = 1.05f, Range = 220, Spread = 0.15f, Reload = 2.3f, Mag = 5, ArmorFactor = 0.15f },
            WeaponId.Smg => new WeaponInfo { Name = "Submachine gun", Damage = 13, Interval = 0.1f, Range = 90, Spread = 1.6f, Reload = 2.0f, Mag = 32, Auto = true, ArmorFactor = 0.08f },
            WeaponId.Faust => new WeaponInfo { Name = "Panzerfaust", Damage = 320, Interval = 1f, Range = 160, Spread = 0.2f, Reload = 0, Mag = 1, ArmorFactor = 1f },
            _ => new WeaponInfo { Name = "Ladle", Damage = 18, Interval = 0.6f, Range = 2.1f, Mag = 0, ArmorFactor = 0f }
        };
        public static readonly WeaponInfo Mg = new WeaponInfo { Name = "Roof gun", Damage = 9, Interval = 0.075f, Range = 320, Spread = 0.5f, Auto = true, ArmorFactor = 0.4f };
    }
}
