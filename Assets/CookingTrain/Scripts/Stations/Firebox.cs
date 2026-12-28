using Unity.Netcode;
using UnityEngine;

namespace CookingTrain
{
    /// <summary>The fire. Swing the shovel cleanly and the coal lands on the grate. With empty hands, rake out the clinker that chokes it.</summary>
    public class Firebox : Interactable
    {
        public Transform door, rake; public PsxLight glow; public Renderer embers; public ParticleSystem flames;
        float open, stroke, last, reach; bool raking; Vector3 rakeHome; Quaternion rakeRest;
        const float WorthRaking = 12f;
        public override Transform HandHold => raking ? rake : null;
        public override bool NeedsHands => true;
        void Awake() { if (rake) { rakeHome = rake.localPosition; rakeRest = rake.localRotation; } }

        public override InteractInfo Query(PlayerCharacter p)
        {
            var h = p.Held.Value; var g = GameManager.I; float f = g.Fuel.Value, c = g.Clinker.Value;
            if (Items.Fuel(h.Id) > 0) return f > 97f ? InteractInfo.Say("Firebox: full") : InteractInfo.Do($"Throw in {Items.Name(h.Id).ToLower()}   fire {Mathf.RoundToInt(f)}%");
            if (h.Empty && c > WorthRaking) return InteractInfo.Hand($"Rake the grate   {(c > 60 ? "choked with clinker" : c > 30 ? "clinker building up" : "a little ash")}");
            return InteractInfo.Say(f < 1 ? "The fire is out! Bring coal" : $"Firebox: {Mathf.RoundToInt(f)}%.  Bring coal");
        }
        public override bool Check(PlayerCharacter p, out SkillCheck c) { float w = .2f + .05f * Mods.For(p, Stat.CoalCarry); c = new SkillCheck("Swing", .6f - w / 2, .6f + w / 2, .95f); return Items.Fuel(p.Held.Value.Id) > 0; }
        public override void ServerUse(PlayerCharacter p) => ServerUse(p, .5f);
        public override void ServerUse(PlayerCharacter p, float skill) { if (Items.Fuel(p.Held.Value.Id) <= 0) return; GameManager.I.ServerFeed(p.Held.Value.Id, skill); p.Held.Value = p.Held.Value.Minus(1); }

        public override void LocalGrip(PlayerCharacter p, Vector2 move, float dt)
        {
            if (!raking) { raking = true; stroke = 0; last = 1; }
            stroke = Mathf.Clamp(stroke + move.y * .006f, -1, 1);
            if (Mathf.Abs(stroke - last) > 1.2f) { last = stroke; RakeRpc(); AudioManager.Play(Sfx.Scrape, transform.position, .8f, Random.Range(.85f, 1.1f)); }
            if (GameManager.I.Clinker.Value <= 1f) LocalGripEnd(p, false);
        }
        public override void LocalGripEnd(PlayerCharacter p, bool tapped) => raking = false;
        [Rpc(SendTo.Server)] void RakeRpc() { GameManager.I.ServerRake(8f); GameManager.I.FxRpc(Fx.Rake, transform.position, Vector3.back); }

        void Update()
        {
            if (!IsSpawned || !GameManager.I) return; float dt = Time.deltaTime;
            float f = GameManager.I.Fuel.Value / 100f, choke = GameManager.I.Clinker.Value / 100f;
            var me = PlayerCharacter.Local; open = Mathf.MoveTowards(open, me != null && (me.Position - transform.position).magnitude < 2.6f ? 1 : 0, dt * 3f);
            if (door) door.localRotation = Quaternion.Euler(0, -115f * Mathf.SmoothStep(0, 1, open), 0);
            if (glow) glow.intensity = Mathf.Lerp(.05f, 2.7f, Mathf.Sqrt(f)) * Mathf.Lerp(.55f, 1f, open) * (1 - .35f * choke);
            if (embers) { var c = Color.Lerp(new Color(.08f, .02f, .01f), new Color(1f, .62f, .3f), Mathf.Sqrt(f) * (1 - .45f * choke)); PsxProps.SetEmission(embers, c * (f > .01f ? 1.7f + .25f * Mathf.Sin(Time.time * 6f) : .3f)); }
            if (flames) { var e = flames.emission; e.rateOverTime = f * 34f * (1 - .5f * choke); }
            if (rake)
            {
                reach = Mathf.Lerp(reach, raking ? 1 : 0, dt * 8f); var work = new Vector3(.04f, .02f - .05f * stroke, -.62f + stroke * .2f);
                rake.localPosition = Vector3.Lerp(rakeHome, work, reach); rake.localRotation = Quaternion.Slerp(rakeRest, Quaternion.Euler(84, 0, 0), reach);
            }
        }
    }
}
