namespace WinterDesktop;

internal readonly struct TrafficTowPair
{
	internal readonly int Cargo;
	internal readonly int Tow;
	internal readonly float CargoX;
	internal readonly float TowX;
	internal readonly float Direction;
	internal readonly int CargoIncident;

	internal TrafficTowPair(int cargo, int tow, float cargoX, float towX, float direction, int cargoIncident)
	{
		Cargo = cargo;
		Tow = tow;
		CargoX = cargoX;
		TowX = towX;
		Direction = direction;
		CargoIncident = cargoIncident;
	}

	internal bool Contains(int id) => id == Cargo || id == Tow;

	internal float Position(int id) => id == Cargo ? CargoX : TowX;

	internal static TrafficTowPair? Find(World w, int id)
	{
		if (w.GolfTrafficTow is TrafficTowPair golf && golf.Contains(id))
			return golf;
		if (w.RoverTrafficTow is TrafficTowPair rover && rover.Contains(id))
			return rover;
		return null;
	}

	internal static void StartRecovery(World w, TrafficTowPair pair, int stopped, float x)
	{
		int incident = w.IncidentKind;
		float shift = x - pair.Position(stopped);
		w.ManualCar = pair.Cargo;
		w.ManualX = pair.CargoX + shift;
		w.ManualDirection = pair.Direction;
		w.IncidentKind = stopped == pair.Cargo ? System.Math.Max(incident, pair.CargoIncident) : pair.CargoIncident;
		if (!w.SceneStarting)
			w.PrimaryIncidentKind = w.IncidentKind;
		w.DispatchVehicle = pair.Tow;
		w.DispatchX = pair.TowX + shift;
		w.DispatchFacing = pair.Direction;
		w.DispatchBroken = stopped == pair.Tow && incident == 2;
		w.RecoveryStage = 4;
		w.RecoveryStageTime = w.AnimationTime;
	}
}
