using UnityEngine;

public class ResetOxygen : MonoBehaviour
{
    [Tooltip("The single fixed oxygen connection at this planet's landing site.")]
    [SerializeField] private bool landingSupply;
    internal static ResetOxygen LandingSupply { get; private set; }
    internal bool Connected => isActiveAndEnabled && (!landingSupply || this == LandingSupply);

    private void Start()
    {
        if (!landingSupply) return;
        if (LandingSupply) { gameObject.SetActive(false); return; }
        LandingSupply = this;
    }

    private void OnDestroy()
    {
        if (LandingSupply == this) LandingSupply = null;
    }

    private SuitAirGauge gauge;
    private void Awake() => gauge = GetComponentInChildren<SuitAirGauge>();

    // Find the player from the collider, so names and other trigger visitors do not matter.
    private void OnTriggerStay(Collider collision)
    {
        if (!Connected) return;
        var player = collision.GetComponentInParent<PlayerMovement>();
        if (player == null || !player.CanUseSuitOxygen) return;
        if (gauge) gauge.Visit(player);
        else
        {
            player.SetOxygenStation(transform);
            player.ResetDistance();
        }
    }
}
