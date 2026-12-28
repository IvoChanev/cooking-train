using System;
using System.Collections.Generic;
using UnityEngine;

namespace CookingTrain
{
    public enum Stat : byte
    {
        FuelEfficiency, TrainSpeed, PotYield, CookSpeed, BurnGrace, ChopSpeed, ColdResist, InteriorHeat, HullArmor,
        MaxHealth, MoveSpeed, MgDamage, WeaponDamage, MgCooling, FoodRestock, CoalRestock, CoalCarry, FaustRestock,
        RepairSpeed, RadioIntel, SmgUnlocked, StampBonus, HopeShield, StartCoal, StartFood, RationStretch, ReviveSpeed,
        Luck, EternalEmber
    }

    public enum Rarity : byte { Common, Uncommon, Rare, Legendary }

    public class Upgrade
    {
        public string Name, Desc; public Rarity Rarity; public bool Unique; public ItemId Icon; public (Stat, float)[] Effects;
        public Upgrade(Rarity r, ItemId icon, string name, string desc, bool unique, params (Stat, float)[] fx)
        { Rarity = r; Icon = icon; Name = name; Desc = desc; Unique = unique; Effects = fx; }
    }

    /// <summary>Run upgrades: offered three at a time after a station, lost when the run ends.</summary>
    public static class Upgrades
    {
        public static readonly Upgrade[] All =
        {
            new(Rarity.Common, ItemId.Flour, "Thicker Coats", "The cold bites 15% slower.", false, (Stat.ColdResist, .15f)),
            new(Rarity.Common, ItemId.CabbageCut, "Sharper Knives", "Chop and knead 35% faster.", false, (Stat.ChopSpeed, .35f)),
            new(Rarity.Common, ItemId.Coal, "Dry Coal", "The fire burns 15% longer.", false, (Stat.FuelEfficiency, .15f)),
            new(Rarity.Common, ItemId.SupplyCrate, "Extra Sacks", "+3 of every ingredient at each stop.", false, (Stat.FoodRestock, 3f)),
            new(Rarity.Common, ItemId.CoalSack, "Tender Share", "+6 coal at each stop.", false, (Stat.CoalRestock, 6f)),
            new(Rarity.Common, ItemId.AmmoBox, "Welded Plate", "The train takes 12% less damage.", false, (Stat.HullArmor, .12f)),
            new(Rarity.Common, ItemId.AmmoBox, "Oiled Bolts", "Hand weapons hit 20% harder.", false, (Stat.WeaponDamage, .2f)),
            new(Rarity.Common, ItemId.Dough, "Dry Boots", "Everyone moves 8% faster.", false, (Stat.MoveSpeed, .08f)),
            new(Rarity.Uncommon, ItemId.Meal, "Bone Broth", "Every pot yields 1 more meal.", false, (Stat.PotYield, 1f)),
            new(Rarity.Uncommon, ItemId.MeatCut, "Hotter Burners", "Everything cooks 25% faster.", false, (Stat.CookSpeed, .25f)),
            new(Rarity.Uncommon, ItemId.Slop, "Watched Pot", "Food takes 15 seconds longer to burn.", false, (Stat.BurnGrace, 15f)),
            new(Rarity.Uncommon, ItemId.AmmoBox, "Water Jacket", "The roof gun overheats half as fast.", true, (Stat.MgCooling, .5f)),
            new(Rarity.Uncommon, ItemId.SupplyCrate, "Radio Operator", "The radio estimates how many are waiting.", true, (Stat.RadioIntel, 1f)),
            new(Rarity.Uncommon, ItemId.AmmoBox, "Anti-Tank Cache", "+2 Panzerfausts at each stop.", false, (Stat.FaustRestock, 2f)),
            new(Rarity.Uncommon, ItemId.Coal, "Coal Hod", "Carry 2 more coal at once.", false, (Stat.CoalCarry, 2f)),
            new(Rarity.Rare, ItemId.AmmoBox, "Crate of MP 40s", "Submachine guns appear on the weapon rack.", true, (Stat.SmgUnlocked, 1f)),
            new(Rarity.Rare, ItemId.Coal, "Superheated Boiler", "The train runs 20% faster.", false, (Stat.TrainSpeed, .2f)),
            new(Rarity.Rare, ItemId.Meal, "Second Helping", "One in four people brings their own scrap and costs no meal.", false, (Stat.RationStretch, .25f)),
            new(Rarity.Rare, ItemId.Flour, "Double Walls", "Carriages hold more heat. The cold bites 10% slower.", false, (Stat.InteriorHeat, 8f), (Stat.ColdResist, .1f)),
            new(Rarity.Rare, ItemId.Beet, "Field Surgeon", "+40 health. Revive twice as fast.", false, (Stat.MaxHealth, 40f), (Stat.ReviveSpeed, 1f)),
            new(Rarity.Legendary, ItemId.Meal, "The Miracle Pot", "Every pot yields 3 more meals.", true, (Stat.PotYield, 3f)),
            new(Rarity.Legendary, ItemId.AmmoBox, "Flak Vierling", "The roof gun hits twice as hard.", true, (Stat.MgDamage, 1f)),
            new(Rarity.Legendary, ItemId.Coal, "Perpetual Ember", "The fire never drops below a quarter.", true, (Stat.EternalEmber, 25f)),
            new(Rarity.Legendary, ItemId.Dough, "The Priest's Blessing", "Lose half as much hope for the unfed.", true, (Stat.HopeShield, .5f)),
        };

        /// <summary>Picks three distinct upgrades. Score 0..1 is how well the stop went and shifts the odds.</summary>
        public static List<int> Roll(System.Random rng, float score, float luck, Func<int, bool> owned)
        {
            var picks = new List<int>();
            for (int n = 0; n < 3; n++)
            {
                float q = Mathf.Clamp01(score + luck * .12f);
                float legendary = Mathf.Lerp(0f, .1f, q * q), rare = Mathf.Lerp(.02f, .3f, q), uncommon = Mathf.Lerp(.15f, .42f, q);
                float r = (float)rng.NextDouble();
                var want = r < legendary ? Rarity.Legendary : r < legendary + rare ? Rarity.Rare : r < legendary + rare + uncommon ? Rarity.Uncommon : Rarity.Common;
                for (; ; want--)
                {
                    var pool = new List<int>();
                    for (int i = 0; i < All.Length; i++)
                        if (All[i].Rarity == want && !picks.Contains(i) && !(All[i].Unique && owned(i))) pool.Add(i);
                    if (pool.Count > 0) { picks.Add(pool[rng.Next(pool.Count)]); break; }
                    if (want == Rarity.Common) break;
                }
            }
            return picks;
        }
    }

    public class Skill
    {
        public string Name, Desc; public int Branch, Tier, Cost; public bool Crew; public Stat Stat; public float Value;
        public Skill(int branch, int tier, int cost, bool crew, string name, string desc, Stat s, float v)
        { Branch = branch; Tier = tier; Cost = cost; Crew = crew; Name = name; Desc = desc; Stat = s; Value = v; }
    }

    /// <summary>Permanent skills, bought with ration stamps between runs. Each branch is bought top to bottom.</summary>
    public static class Skills
    {
        public static readonly string[] Branches = { "Stoker", "Cook", "Survivor" };
        public static readonly Skill[] All =
        {
            new(0, 0, 20, false, "Strong Back", "Carry 1 more coal.", Stat.CoalCarry, 1),
            new(0, 1, 35, true, "Banked Coals", "Start each run with 6 more coal.", Stat.StartCoal, 6),
            new(0, 2, 45, false, "Riveter", "Patch holes 50% faster.", Stat.RepairSpeed, .5f),
            new(0, 3, 65, true, "Slow Burn", "The fire burns 10% longer.", Stat.FuelEfficiency, .1f),
            new(0, 4, 110, true, "Full Head of Steam", "The train runs 8% faster.", Stat.TrainSpeed, .08f),
            new(1, 0, 20, false, "Quick Hands", "Chop and knead 20% faster.", Stat.ChopSpeed, .2f),
            new(1, 1, 35, true, "Stocked Larder", "Start with 3 more of every ingredient.", Stat.StartFood, 3),
            new(1, 2, 60, true, "Grandmother's Recipe", "Everything cooks 10% faster.", Stat.CookSpeed, .1f),
            new(1, 3, 80, true, "Word of Mouth", "Better odds of rare upgrades.", Stat.Luck, 1),
            new(1, 4, 120, true, "Stretch the Broth", "Every pot yields 1 more meal.", Stat.PotYield, 1),
            new(2, 0, 20, false, "Frostbitten", "The cold bites you 15% slower.", Stat.ColdResist, .15f),
            new(2, 1, 35, false, "Iron Constitution", "+20 health.", Stat.MaxHealth, 20),
            new(2, 2, 50, false, "Marksman", "Hand weapons hit 20% harder.", Stat.WeaponDamage, .2f),
            new(2, 3, 55, false, "Stretcher Bearer", "Revive 75% faster.", Stat.ReviveSpeed, .75f),
            new(2, 4, 95, false, "Second Wind", "Move 8% faster.", Stat.MoveSpeed, .08f),
        };
        public static bool Has(uint bits, int i) => (bits & (1u << i)) != 0;
        public static bool Unlocked(uint bits, int i) => All[i].Tier == 0 || Has(bits, i - 1);
    }

    /// <summary>Totals of everything that changes a number: run upgrades, crew skills, personal skills.</summary>
    public static class Mods
    {
        static readonly float[] run = new float[Enum.GetValues(typeof(Stat)).Length];
        static readonly float[] crewSkills = new float[run.Length];

        public static void Rebuild()
        {
            Array.Clear(run, 0, run.Length); Array.Clear(crewSkills, 0, crewSkills.Length);
            var gm = GameManager.I;
            if (gm != null && gm.Picks != null)
                foreach (var p in gm.Picks) if (p >= 0 && p < Upgrades.All.Length)
                    foreach (var (s, v) in Upgrades.All[p].Effects) run[(int)s] += v;
            uint union = 0;
            foreach (var pl in PlayerCharacter.All) union |= pl.SkillBits.Value;
            for (int i = 0; i < Skills.All.Length; i++)
                if (Skills.All[i].Crew && Skills.Has(union, i)) crewSkills[(int)Skills.All[i].Stat] += Skills.All[i].Value;
        }

        public static float Crew(Stat s) => run[(int)s] + crewSkills[(int)s];
        public static float For(PlayerCharacter p, Stat s)
        {
            float v = Crew(s);
            if (p != null) for (int i = 0; i < Skills.All.Length; i++)
                if (!Skills.All[i].Crew && Skills.All[i].Stat == s && Skills.Has(p.SkillBits.Value, i)) v += Skills.All[i].Value;
            return v;
        }
        /// <summary>Resistance-style stats have diminishing returns so stacking never reaches immunity.</summary>
        public static float Reduce(float amount) => 1f / (1f + Mathf.Max(0, amount));
    }

    [Serializable]
    public class SaveData
    {
        public int stamps, bestStop, totalFed, runs; public uint skills; public string playerName = "";
        public string lastAddress = "127.0.0.1"; public float volume = .8f, sensitivity = 1f; public int pixelHeight = 300; public bool fullscreen = true;

        static SaveData current;
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);
        /// <summary>Overridden by automated tests so they never touch a real save.</summary>
        public static string FileName = "cookingtrain_save.json";
        public static SaveData Current
        {
            get
            {
                if (current != null) return current;
                try { if (System.IO.File.Exists(Path)) current = JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(Path)); }
                catch (Exception e) { Debug.LogWarning("Save could not be read, starting fresh: " + e.Message); }
                current ??= new SaveData();
                if (string.IsNullOrWhiteSpace(current.playerName)) current.playerName = "Cook " + UnityEngine.Random.Range(10, 99);
                return current;
            }
        }
        public static void Save()
        {
            try { System.IO.File.WriteAllText(Path, JsonUtility.ToJson(Current, true)); }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }
    }
}
