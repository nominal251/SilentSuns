// The spares live in this cabinet. Replacing a fuse never consumes hull parts.
public sealed class CabinBreaker
{
    public enum Phase { Online, Tripped, Isolated, Empty, Holding, Fitted, Testing }
    public Phase State { get; private set; }
    public bool Fault => State != Phase.Online;
    public bool Isolated => State >= Phase.Isolated && State <= Phase.Fitted;
    public int Circuit { get; private set; }
    public int Rating => Circuit == 0 ? 5 : 10;
    public string Name => Circuit == 0 ? "Lights" : Circuit == 1 ? "Fans" : "Outlets";
    public string Hint { get; private set; }
    private bool occurred;
    public bool UsedSpare => State >= Phase.Holding || occurred && State == Phase.Online;
    private float remaining;

    public bool Trip(int index)
    {
        if (occurred || index < 0 || index > 2) return false;
        occurred = true;
        Circuit = index;
        State = Phase.Tripped;
        return true;
    }

    // Controls run left to right, followed by the two spares.
    public bool Use(int part)
    {
        if (!Fault || State == Phase.Testing) return false;
        string error = null;
        if (part == 0)
        {
            if (State == Phase.Tripped) State = Phase.Isolated;
            else if (State == Phase.Fitted) { State = Phase.Testing; remaining = .85f; }
            else error = "Fit the replacement before switching on.";
        }
        else if (!Isolated) error = "Live circuit. Switch MAIN off first.";
        else if (State == Phase.Fitted) error = "Fuse fitted. Switch MAIN on.";
        else if (part >= 1 && part <= 3)
        {
            if (part != Circuit + 1) error = "That fuse is intact. Check " + Name + ".";
            else if (State == Phase.Isolated) State = Phase.Empty;
            else if (State == Phase.Holding) State = Phase.Fitted;
            else error = "Take the " + Rating + " A spare first.";
        }
        else if (State == Phase.Isolated) error = "Pull the burnt fuse first.";
        else if (State == Phase.Holding) error = "Fit the spare in the empty socket.";
        else if (part != (Rating == 5 ? 4 : 5)) error = "Wrong size. Use the " + Rating + " A spare.";
        else State = Phase.Holding;
        Hint = error;
        return error == null;
    }
    public bool Tick(float seconds)
    {
        if (State != Phase.Testing || (remaining -= seconds) > 0) return false;
        State = Phase.Online;
        return true;
    }
}
