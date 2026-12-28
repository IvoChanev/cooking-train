using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>The tea set in the compartment. A few cups between stops, and each one puts some life back into frozen fingers.</summary>
    public class TeaTable : Interactable
    {
        public Transform pot; public ParticleSystem steam; float pour = 1f; Vector3 home; Quaternion rest;
        public readonly NetworkVariable<int> Cups = new(4); int leg = -1;
        public override bool NeedsHands => false;
        void Awake() { home = pot.localPosition; rest = pot.localRotation; }
        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); Cups.OnValueChanged += (a, b) => { if (b < a) { pour = 0; AudioManager.Play(Sfx.Pour, transform.position, .8f); } }; }
        public override void ServerReset() { Cups.Value = 4; leg = -1; }
        public override InteractInfo Query(PlayerCharacter p) => Cups.Value <= 0 ? InteractInfo.Say("The pot is empty until the next stop") : p.Warmth.Value > 92 ? InteractInfo.Say($"Hot tea, {Cups.Value} cups left. Save it for when you are cold") : InteractInfo.Do($"Drink hot tea  ({Cups.Value} left)", 1.1f);
        public override void ServerUse(PlayerCharacter p) { Cups.Value--; p.Warmth.Value = Mathf.Min(100, p.Warmth.Value + 45f); p.Health.Value = Mathf.Min(p.MaxHealth, p.Health.Value + 10f); }
        void Update()
        {
            if (!IsSpawned) return; if (IsServer && GameManager.I.Leg.Value != leg) { leg = GameManager.I.Leg.Value; Cups.Value = 3 + PlayerCharacter.All.Count; }
            pour = Mathf.Min(1, pour + Time.deltaTime * .8f); float t = Mathf.Sin(pour * Mathf.PI); pot.localPosition = home + new Vector3(0, .14f * t, 0); pot.localRotation = rest * Quaternion.Euler(38f * t, 0, 0);
            var e = steam.emission; bool on = Cups.Value > 0; if (e.enabled != on) e.enabled = on;
        }
    }
}
