using UnityEngine;

public class ResetOxygen : MonoBehaviour
{
    [Tooltip("The single fixed oxygen connection at this planet's landing site.")]
    [SerializeField] private bool landingSupply;
    [SerializeField, Min(1)] private float connectionReach = 12;
    [Tooltip("For isolated oxygen bell tests only. Allow this supply away from the landed ship.")]
    [SerializeField] private bool prototypeSupply;
    private Transform connector;
    internal static ResetOxygen LandingSupply { get; private set; }
    private Vector3 site;
    internal bool Connected => isActiveAndEnabled && (landingSupply
        ? this == LandingSupply && (transform.position - site).sqrMagnitude < .01f &&
          (prototypeSupply || InReach)
        : !SceneSwap.OnSurface);

    private bool InReach => connector &&
        Vector3.Distance(transform.position, connector.position) <= connectionReach;

    private void Start()
    {
        if (!landingSupply) return;
        if (LandingSupply) { gameObject.SetActive(false); return; }
        var lander = FindFirstObjectByType<Lander>();
        if (lander && lander.landerButton) connector = lander.landerButton.transform;
        site = transform.position;
        LandingSupply = this;
        // A loose bell beside an old blockout is not a second source of air.
        if (!Connected) gameObject.SetActive(false);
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
