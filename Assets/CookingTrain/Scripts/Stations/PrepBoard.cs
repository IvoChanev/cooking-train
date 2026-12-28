using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>Cutting board, or kneading board when knead is set. Hold E with raw food in hand.</summary>
    public class PrepBoard : Interactable
    {
        public bool knead;
        public Transform tool;
        float anim;

        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value;
            float speed = 1f + Mods.For(p, Stat.ChopSpeed);
            if (knead)
                return h.Id == ItemId.Flour ? InteractInfo.Do($"Knead {h.Count} dough", (.6f + .75f * h.Count) / speed) : InteractInfo.Say("Kneading board. Bring flour");
            return Items.Chopped(h.Id) != ItemId.None ? InteractInfo.Do($"Chop {h.ToString().ToLower()}", (.4f + .55f * h.Count) / speed) : InteractInfo.Say("Cutting board. Bring raw food");
        }

        public override void ServerUse(PlayerCharacter p)
        {
            var h = p.Held.Value;
            p.Held.Value = new ItemStack(knead ? ItemId.Dough : Items.Chopped(h.Id), h.Count);
        }

        public override void LocalHoldTick(PlayerCharacter p, float dt) { anim = .15f; HoldSound(knead ? Sfx.Knead : Sfx.Chop, knead ? .38f : .21f, dt); }

        void Update()
        {
            if (tool == null) return;
            anim -= Time.deltaTime;
            float a = anim > 0 ? Mathf.Abs(Mathf.Sin(Time.time * 15f)) : 0;
            tool.localRotation = Quaternion.Slerp(tool.localRotation, Quaternion.Euler(-38f * a, 0, 0), Time.deltaTime * 25f);
        }
    }
}
