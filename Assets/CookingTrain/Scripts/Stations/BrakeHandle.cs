using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>The train brake. Harder is quicker, and a stop made by hand is easier on everything than one made by the emergency valve.</summary>
    public class BrakeHandle : LeverControl
    {
        static readonly string[] Names = { "off", "light", "full service", "emergency" };
        protected override int Steps => GameManager.BrakeSteps;
        protected override int Value => GameManager.I.Brake.Value;
        protected override float Direction => -1f;
        protected override void Send(int step) => SetRpc((byte)step);
        [Rpc(SendTo.Server)] void SetRpc(byte step) => GameManager.I.ServerSetBrake(step);
        public override void ServerUse(PlayerCharacter p) => GameManager.I.ServerSetBrake((Value + 1) % (Steps + 1));
        public override InteractInfo Query(PlayerCharacter p) => GameManager.I.CurPhase.Value == Phase.Travel ? InteractInfo.Hand($"Brake: {Names[GameManager.I.Brake.Value]}") : InteractInfo.Say("Brake: set");
    }
}
