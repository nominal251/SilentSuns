// Keep the original scene binding and inherited timeToBreak setting.
public class BrinicleScript : FragileGround
{
    protected override string Cause => "Brinicle";
    protected override bool Lethal => true;
}
