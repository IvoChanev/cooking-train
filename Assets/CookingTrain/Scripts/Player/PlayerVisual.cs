using UnityEngine;
using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>What other players see of a crew member.</summary>
    public class PlayerVisual : NetworkBehaviour
    {
        public HumanoidRig rig; public Renderer[] scarves; public GameObject root;
        public static readonly Color[] Colors = { new(.85f, .22f, .15f), new(.22f, .45f, .80f), new(.88f, .68f, .18f), new(.30f, .62f, .34f) };
        PlayerCharacter me; GameObject model; ItemId shownItem; int shownWeapon = -1; Vector3 last; float speed;

        public override void OnNetworkSpawn()
        {
            me = GetComponent<PlayerCharacter>(); last = transform.position;
            foreach (var s in scarves) s.sharedMaterial = new Material(s.sharedMaterial) { color = Colors[me.ColorIndex] };
            root.SetActive(!IsOwner);
            me.Fired += () => { if (me.Weapon.Value == WeaponId.Ladle && !me.OnGun) rig.Swing(); };
            if (!IsOwner) transform.position = me.NetPose.Value.Pos;
        }

        void Update()
        {
            if (!IsSpawned || IsOwner) return;
            var p = me.NetPose.Value; float dt = Time.deltaTime;
            bool jump = (transform.position - p.Pos).sqrMagnitude > 9f;
            transform.position = jump ? p.Pos : Vector3.Lerp(transform.position, p.Pos, 1f - Mathf.Exp(-14f * dt));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, me.BunkIndex.Value >= 0 ? 0 : p.Yaw, 0), 1f - Mathf.Exp(-14f * dt));
            var d = transform.position - last; d.y = 0; last = transform.position;
            speed = Mathf.Lerp(speed, jump ? 0 : d.magnitude / Mathf.Max(dt, .001f), dt * 9f);
            root.SetActive(me.Life.Value != LifeState.Dead || TrainLayout.CarAt(p.Pos) >= 0);
            bool bunk = me.BunkIndex.Value >= 0;
            rig.Pose = me.Life.Value == LifeState.Dead ? RigPose.Dead : me.Life.Value == LifeState.Downed ? RigPose.Downed : bunk ? RigPose.Lie : RigPose.Stand;
            rig.Speed = me.Busy ? 0 : speed; rig.LookPitch = me.Busy && !me.OnGun ? 0 : p.Pitch;
            bool gun = p.Armed && me.Weapon.Value != WeaponId.Ladle;
            rig.Aiming = !me.IsOut && (me.OnGun || gun); rig.Carrying = !me.Held.Value.Empty && !p.Armed;
            rig.Shivering = me.Warmth.Value < 35 && speed < .5f && !rig.Carrying && !rig.Aiming;

            var item = p.Armed || me.IsOut ? ItemId.None : me.Held.Value.Id; int weapon = p.Armed && !me.OnGun && !me.IsOut ? (int)me.Weapon.Value : -1;
            if (item == shownItem && weapon == shownWeapon) return;
            shownItem = item; shownWeapon = weapon; if (model) Destroy(model);
            if (item != ItemId.None) { model = GameAssets.I.MakeItem(item, rig.body); model.transform.localPosition = new Vector3(0, 1.02f, .48f); }
            else if (weapon >= 0) { model = Instantiate(GameAssets.I.weaponModels[weapon], rig.hand); model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.Euler(90, 0, 0); }
        }
    }
}
