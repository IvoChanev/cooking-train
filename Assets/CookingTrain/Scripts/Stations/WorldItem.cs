using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>An item lying on a counter, the floor, or the ground outside. Ground items are left behind as the train moves.</summary>
    public class WorldItem : Interactable
    {
        public static new readonly List<WorldItem> All = new();
        public readonly NetworkVariable<ItemStack> Stack = new();
        readonly NetworkVariable<Vector3> rest = new();
        readonly NetworkVariable<float> droppedAt = new(-1f); // track distance when dropped on the ground, or -1 when aboard

        readonly NetworkVariable<Vector3> hand = new();                        // where it left somebody's hands

        GameObject model; ItemId shown; float fly = -1f; bool landed;

        public static WorldItem ServerSpawn(ItemStack stack, Vector3 pos, Vector3? from = null)
        {
            var go = Instantiate(GameAssets.I.worldItemPrefab, pos, Quaternion.identity);
            var w = go.GetComponent<WorldItem>();
            w.Stack.Value = stack; w.rest.Value = pos; w.hand.Value = from ?? pos;
            w.droppedAt.Value = TrainLayout.OnTrain(pos) ? -1f : GameManager.I.Distance.Value;
            w.NetworkObject.Spawn(true);
            return w;
        }

        /// <summary>Finds the surface under a drop point.</summary>
        public static Vector3 RestingPoint(Vector3 from)
        {
            Vector3 best = from; float d = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from + Vector3.up * .15f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= d || h.collider.name == Footing.KeepOff || h.collider.GetComponentInParent<PlayerCharacter>() || h.collider.GetComponentInParent<Enemy>() || h.collider.GetComponentInParent<WorldItem>()) continue;
                d = h.distance; best = h.point;
            }
            return best;
        }

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); fly = (hand.Value - rest.Value).sqrMagnitude > .01f ? 0 : 1; landed = fly >= 1; Place(); }
        public override void OnNetworkDespawn() { base.OnNetworkDespawn(); All.Remove(this); }

        void Update() { if (IsSpawned) Place(); }

        void Place()
        {
            var p = rest.Value;
            if (droppedAt.Value >= 0) p.z -= GameManager.I.ViewDistance - droppedAt.Value;
            if (fly < 1f)
            {
                // A short toss: out of the hands, down in an arc, and a little bounce where it lands.
                fly = Mathf.Min(1f, fly + Time.deltaTime * 3.1f); float drop = Mathf.Clamp01(fly / .72f), hop = fly > .72f ? Mathf.Sin((fly - .72f) / .28f * Mathf.PI) * .05f : 0;
                p = new Vector3(Mathf.Lerp(hand.Value.x, p.x, drop), Mathf.Lerp(hand.Value.y, p.y, drop * drop) + hop, Mathf.Lerp(hand.Value.z, p.z, drop));
                if (drop >= 1f && !landed) { landed = true; AudioManager.Play(TrainLayout.OnTrain(p) ? Sfx.Thump : Sfx.StepSnow, p, .7f, Random.Range(.85f, 1.1f)); }
            }
            transform.position = p;
            if (shown != Stack.Value.Id)
            {
                if (model) Destroy(model);
                shown = Stack.Value.Id;
                if (shown != ItemId.None) { model = GameAssets.I.MakeItem(shown, transform); model.transform.localRotation = Quaternion.Euler(0, NetworkObjectId * 57f % 360f, 0); }
            }
            if (IsServer && p.z < -90f) NetworkObject.Despawn();
        }

        public override InteractInfo Query(PlayerCharacter p) => p.RoomFor(Stack.Value.Id) > 0 ? InteractInfo.Do($"Pick up {Stack.Value.ToString().ToLower()}") : InteractInfo.Say($"{Stack.Value}. Hands full");
        public override void ServerUse(PlayerCharacter p)
        {
            var s = Stack.Value; int n = p.ServerGive(s.Id, s.Count, s.Q);
            if (n >= s.Count) NetworkObject.Despawn(); else Stack.Value = s.Minus(n);
        }
    }
}
