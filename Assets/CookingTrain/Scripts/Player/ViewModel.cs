using UnityEngine;

namespace CookingTrain
{
    /// <summary>Hands, held item and weapon seen by the local player.</summary>
    [DefaultExecutionOrder(150)]
    public class ViewModel : MonoBehaviour
    {
        public Transform handL, handR;
        Transform root; GameObject model; ItemId item; int weapon = -2; Vector3 sway; float raise;

        void Awake() { root = new GameObject("Held").transform; root.SetParent(transform, false); }

        void LateUpdate()
        {
            var me = PlayerCharacter.Local; var c = PlayerController.Local;
            bool show = me != null && c != null && !UIManager.CameraTaken && !me.IsOut && me.BunkIndex.Value < 0 && !me.OnGun;
            root.gameObject.SetActive(show); if (!show) { handL.gameObject.SetActive(false); handR.gameObject.SetActive(false); return; }

            var wantItem = c.Armed ? ItemId.None : me.Held.Value.Id; int wantWeapon = c.Armed ? (int)me.Weapon.Value : -1;
            if (wantItem != item || wantWeapon != weapon)
            {
                item = wantItem; weapon = wantWeapon; raise = 0; if (model) Destroy(model); model = null;
                if (item != ItemId.None) model = GameAssets.I.MakeItem(item, root); else if (weapon >= 0) { model = Instantiate(GameAssets.I.weaponModels[weapon], root); model.transform.localPosition = Vector3.zero; }
            }
            float dt = Time.deltaTime; raise = Mathf.MoveTowards(raise, 1, dt * 4f);
            var look = LookDelta(); sway = Vector3.Lerp(sway, new Vector3(-look.x, look.y, 0) * .0016f, dt * 9f);
            float t = Time.time, walk = Mathf.Clamp01(c.PlanarSpeed / 4f);
            var bob = new Vector3(Mathf.Sin(t * 7f) * .010f, -Mathf.Abs(Mathf.Cos(t * 7f)) * .014f, 0) * walk;
            float cold = Mathf.InverseLerp(40, 5, me.Warmth.Value); bob += new Vector3(Mathf.Sin(t * 51f), Mathf.Cos(t * 43f), 0) * (.004f * cold);
            float drop = (1f - Mathf.SmoothStep(0, 1, raise)) * .35f + (c.Reloading ? .14f : 0);

            if (weapon >= 0)
            {
                bool ladle = weapon == (int)WeaponId.Ladle, tube = weapon == (int)WeaponId.Faust, aim = GameInput.Aim.IsPressed() && !ladle && UIManager.GameplayInput;
                var hip = ladle ? new Vector3(.24f, -.22f, .42f) : tube ? new Vector3(.2f, -.12f, .35f) : new Vector3(.17f, -.17f, .38f);
                root.localPosition = Vector3.Lerp(root.localPosition, (aim ? new Vector3(0, -.105f, .3f) : hip) + Vector3.back * (c.Recoil * .06f), dt * 16f) + sway + bob * .3f + Vector3.down * (drop * dt * 16f);
                float s = c.SwingT; root.localRotation = Quaternion.Euler(-c.Recoil * 5f + (c.Reloading ? 32f : 0) + (ladle ? Mathf.Sin(Mathf.Clamp01(s) * Mathf.PI) * 75f : 0), ladle ? -18f : 0, 0);
                Hands(ladle ? null : root.TransformPoint(new Vector3(-.02f, -.05f, .22f)), root.TransformPoint(new Vector3(.01f, -.06f, -.02f)));
            }
            else if (item != ItemId.None)
            {
                bool big = item is ItemId.CoalSack or ItemId.SupplyCrate or ItemId.AmmoBox or ItemId.SnowBucket;
                root.localPosition = (big ? new Vector3(0, -.42f, .66f) : new Vector3(0, -.31f, .5f)) + sway + bob + Vector3.down * drop; root.localRotation = Quaternion.Euler(0, 20f, 0);
                float w = big ? .21f : .13f, y = big ? .06f : .01f;
                Hands(transform.TransformPoint(root.localPosition + new Vector3(-w, y, -.06f)), transform.TransformPoint(root.localPosition + new Vector3(w, y, -.06f)));
            }
            else
            {
                root.localPosition = Vector3.zero;
                float reach = c.HoldProgress > 0 ? .12f + Mathf.Sin(t * 14f) * .03f : Mathf.Sin(Mathf.Clamp01(c.SwingT) * Mathf.PI) * (c.SwingT < 1 ? .16f : 0);
                Vector3? L = null, Rr = null;
                if (reach > .01f || cold > .3f) { Rr = transform.TransformPoint(new Vector3(.17f, -.27f, .36f + reach) + bob); if (cold > .3f || c.HoldProgress > 0) L = transform.TransformPoint(new Vector3(-.15f, -.27f, .36f + reach) + bob); }
                Hands(L, Rr);
            }
        }

        static Vector2 LookDelta() => UIManager.GameplayInput ? GameInput.Look.ReadValue<Vector2>() : Vector2.zero;

        void Hands(Vector3? l, Vector3? r)
        {
            handL.gameObject.SetActive(l.HasValue); handR.gameObject.SetActive(r.HasValue);
            if (l.HasValue) handL.position = l.Value; if (r.HasValue) handR.position = r.Value;
        }
    }
}
