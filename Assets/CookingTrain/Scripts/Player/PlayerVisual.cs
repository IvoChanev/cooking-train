using UnityEngine;
using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>What other players see of a crew member.</summary>
    public class PlayerVisual : NetworkBehaviour
    {
        public GameObject root;
        public static readonly Color[] Colors = { new(.85f, .22f, .15f), new(.22f, .45f, .80f), new(.88f, .68f, .18f), new(.30f, .62f, .34f) };
        PlayerCharacter me; HumanoidRig rig; GameObject model; ItemId shownItem; int shownWeapon = -1; Vector3 last; float speed;
        public Vector3 HeadPoint => rig != null ? rig.bones[HumanoidRig.Head].position + Vector3.up * .34f : transform.position + Vector3.up * 2f;

        public override void OnNetworkSpawn()
        {
            me = GetComponent<PlayerCharacter>(); last = transform.position;
            rig = Instantiate(GameAssets.I.playerModels[me.ColorIndex], root.transform).GetComponent<HumanoidRig>();
            var m = rig.skin.sharedMaterials; for (int i = 0; i < m.Length; i++) if (m[i].name == "h_scarf") PsxProps.SetTint(rig.skin, Color.Lerp(Colors[me.ColorIndex], Color.white, .15f) * 1.25f, i);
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
            rig.Pose = me.Life.Value == LifeState.Dead ? RigPose.Dead : me.Life.Value == LifeState.Downed ? RigPose.Downed : bunk ? RigPose.Lie : me.OnGun ? RigPose.Gunner : RigPose.Stand;
            rig.Speed = me.Busy ? 0 : speed; rig.LookPitch = me.Busy && !me.OnGun ? 0 : p.Pitch;
            bool gun = p.Armed && me.Weapon.Value != WeaponId.Ladle;
            rig.Aiming = !me.IsOut && (me.OnGun || gun); rig.Carrying = !me.Held.Value.Empty && !p.Armed;
            rig.Shivering = me.Warmth.Value < 40 && speed < .5f && !rig.Carrying && !rig.Aiming;
            rig.Work = WorkPose.None; if (!me.Busy) foreach (var x in Interactable.All) if (x is WorkStation w && w.Worker.Value == OwnerClientId) rig.Work = w.Pose;

            var item = p.Armed || me.IsOut ? ItemId.None : me.Held.Value.Id; int weapon = p.Armed && !me.OnGun && !me.IsOut ? (int)me.Weapon.Value : -1;
            if (item == shownItem && weapon == shownWeapon) return;
            shownItem = item; shownWeapon = weapon; if (model) Destroy(model);
            if (item != ItemId.None) { model = GameAssets.I.MakeItem(item, rig.Mount); rig.CarryHalfWidth = item is ItemId.CoalSack or ItemId.SupplyCrate or ItemId.AmmoBox ? .23f : item is ItemId.SnowBucket or ItemId.Slop ? .17f : .11f; }
            else if (weapon == (int)WeaponId.Ladle) { model = Instantiate(GameAssets.I.weaponModels[weapon], rig.bones[HumanoidRig.HandR]); model.transform.localPosition = new Vector3(0, -.07f, .02f); model.transform.localRotation = Quaternion.Euler(4, 0, 0); }
            else if (weapon >= 0) { model = Instantiate(GameAssets.I.weaponModels[weapon], rig.Mount); model.transform.localPosition = Vector3.zero; rig.GripL = weapon == (int)WeaponId.Smg ? new Vector3(0, -.12f, .16f) : new Vector3(0, -.04f, .26f); }
        }
    }
}
