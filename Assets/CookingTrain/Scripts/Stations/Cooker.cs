using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    public enum CookerKind : byte { Pot, Oven, Pan }

    /// <summary>Soup pot, bread oven or frying pan. Food goes in, cooks, and burns if nobody comes back for it.</summary>
    public class Cooker : Interactable
    {
        public static readonly List<Cooker> AllCookers = new();
        public CookerKind kind;
        public GameObject waterVisual, foodVisual, doneVisual, burntVisual;
        public Transform fillLevel;
        public ParticleSystem steam, smoke;

        public readonly NetworkVariable<uint> Contents = new();   // one byte per ingredient
        public readonly NetworkVariable<bool> Water = new();
        public readonly NetworkVariable<float> Progress = new();  // 0..1 cooking, 1..2 on the way to burnt
        public readonly NetworkVariable<byte> Servings = new();

        public int Capacity => kind == CookerKind.Pan ? 2 : 4;
        float CookTime => kind switch { CookerKind.Pot => 22f, CookerKind.Oven => 28f, _ => 9f };
        float BurnTime => (kind switch { CookerKind.Pot => 34f, CookerKind.Oven => 26f, _ => 13f }) + Mods.Crew(Stat.BurnGrace);
        public int Count => (int)((Contents.Value & 255) + (Contents.Value >> 8 & 255) + (Contents.Value >> 16 & 255) + (Contents.Value >> 24 & 255));
        public int Kinds { get { int n = 0; for (int i = 0; i < 4; i++) if ((Contents.Value >> (i * 8) & 255) > 0) n++; return n; } }
        public bool Done => Progress.Value >= 1f && Progress.Value < 2f;
        public bool Burnt => Progress.Value >= 2f;
        public bool Cooking => Count > 0 && (kind != CookerKind.Pot || Water.Value) && Progress.Value < 1f;
        string Label => kind switch { CookerKind.Pot => "Soup pot", CookerKind.Oven => "Bread oven", _ => "Frying pan" };

        public bool Accepts(ItemId id) => kind switch { CookerKind.Pot => Items.GoesInPot(id), CookerKind.Oven => id == ItemId.Dough, _ => id == ItemId.MeatCut };
        /// <summary>A pot gives a meal per ingredient, plus more for a varied soup.</summary>
        public int Yield => kind == CookerKind.Pot ? Count + (Kinds >= 3 ? 2 : Kinds == 2 ? 1 : 0) + (int)Mods.Crew(Stat.PotYield) : Count * 2;

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); AllCookers.Add(this); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); AllCookers.Remove(this); }
        public override void ServerReset() { Contents.Value = 0; Water.Value = false; Progress.Value = 0; Servings.Value = 0; }

        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value;
            if (Burnt) return h.Empty ? InteractInfo.Do("Scrape out the burnt slop", .8f) : InteractInfo.Say($"{Label}: burnt. Empty your hands to clear it");
            if (Done) return p.RoomFor(ItemId.Meal) > 0 ? InteractInfo.Do($"Take {Servings.Value} hot meals") : InteractInfo.Say($"{Label}: ready! Empty your hands");
            if (kind == CookerKind.Pot && h.Id == ItemId.SnowBucket) return Water.Value ? InteractInfo.Say("Soup pot: already has water") : InteractInfo.Do("Melt the snow into the pot");
            if (Accepts(h.Id)) return Count < Capacity ? InteractInfo.Do($"Add {Items.Name(h.Id).ToLower()}  ({Count}/{Capacity})") : InteractInfo.Say($"{Label}: full");
            if (Cooking) return InteractInfo.Say($"{Label}: cooking {Mathf.RoundToInt(Progress.Value * 100)}%  ({Count}/{Capacity})");
            return InteractInfo.Say(kind switch
            {
                CookerKind.Pot => Count > 0 ? "Soup pot: needs a bucket of snow" : Water.Value ? "Soup pot: needs chopped food" : "Soup pot: needs snow and chopped food",
                CookerKind.Oven => "Bread oven: bring dough", _ => "Frying pan: bring sliced meat"
            });
        }

        public override void ServerUse(PlayerCharacter p)
        {
            var h = p.Held.Value;
            if (Burnt) { p.ServerGive(ItemId.Slop, 1); ServerReset(); return; }
            if (Done) { Servings.Value -= (byte)p.ServerGive(ItemId.Meal, Servings.Value); if (Servings.Value == 0) ServerReset(); return; }
            if (h.Id == ItemId.SnowBucket) { Water.Value = true; p.Held.Value = ItemStack.None; return; }
            int n = Mathf.Min(h.Count, Capacity - Count);
            int slot = h.Id == ItemId.Dough ? 0 : h.Id - ItemId.PotatoCut;
            Contents.Value += (uint)n << (slot * 8);
            Progress.Value *= .55f; // cold food slows the pot
            p.Held.Value = h.Minus(n);
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && Count > 0 && (Cooking || Done) && GameManager.I.CurPhase.Value != Phase.Reward)
            {
                float before = Progress.Value;
                float after = before < 1f ? Mathf.Min(1f, before + GameManager.SimDt * (1f + Mods.Crew(Stat.CookSpeed)) / CookTime) : Mathf.Min(2f, before + GameManager.SimDt / BurnTime);
                Progress.Value = after;
                if (before < 1f && after >= 1f) { Servings.Value = (byte)Yield; GameManager.I.FxRpc(Fx.CookDone, transform.position, default); }
                if (after >= 2f) { Servings.Value = 0; GameManager.I.FxRpc(Fx.Burnt, transform.position, default); GameManager.I.Announce($"{Label} burnt!", false); }
            }
            if (waterVisual) waterVisual.SetActive(Water.Value && !Burnt);
            if (foodVisual) foodVisual.SetActive(Count > 0 && Progress.Value < 1f);
            if (doneVisual) doneVisual.SetActive(Done);
            if (burntVisual) burntVisual.SetActive(Burnt);
            if (fillLevel) { var s = fillLevel.localPosition; s.y = Mathf.Lerp(.02f, .2f, Count / 4f); fillLevel.localPosition = s; }
            Emit(steam, Cooking || Done); Emit(smoke, Burnt || Progress.Value > 1.6f);
        }

        static void Emit(ParticleSystem ps, bool on) { if (ps == null) return; var e = ps.emission; if (e.enabled != on) e.enabled = on; }
    }
}
