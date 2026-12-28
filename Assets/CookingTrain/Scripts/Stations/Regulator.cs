using Unity.Netcode;

namespace CookingTrain
{
    /// <summary>Lets steam into the cylinders. Opening it at a stop is also what sends the train on its way.</summary>
    public class Regulator : LeverControl
    {
        static readonly string[] Names = { "shut", "a quarter open", "half open", "three quarters open", "wide open" };
        protected override int Steps => GameManager.Notches;
        protected override int Value => GameManager.I.Regulator.Value;
        protected override void Send(int step) => SetRpc((byte)step);
        [Rpc(SendTo.Server)] void SetRpc(byte step) => GameManager.I.ServerSetRegulator(step);
        public override void ServerUse(PlayerCharacter p) => GameManager.I.ServerSetRegulator(2);
        public override InteractInfo Query(PlayerCharacter p)
        {
            var g = GameManager.I;
            return g.CurPhase.Value switch
            {
                Phase.Depot => InteractInfo.Hand("Regulator: open it to start the journey"),
                Phase.Station when g.DepartTimer.Value < 0 => InteractInfo.Hand(g.CrowdFed.Value < g.CrowdTotal.Value ? $"Regulator: depart and leave {g.CrowdTotal.Value - g.CrowdFed.Value} hungry" : "Regulator: depart"),
                Phase.Station => InteractInfo.Say("Departing..."),
                Phase.Travel => InteractInfo.Hand($"Regulator: {Names[g.Regulator.Value]}"),
                _ => InteractInfo.Say("Regulator")
            };
        }
    }
}
