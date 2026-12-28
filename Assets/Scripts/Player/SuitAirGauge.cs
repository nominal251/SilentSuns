using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Everything on the bell is driven by the same suit reading as the visor.
public sealed class SuitAirGauge : MonoBehaviour
{
    public Transform spindle, port, starboard;
    public Renderer pilot, door;
    public Renderer[] segments;
    public Material ready, filling, off;
    public AudioSource airflow, track;
    public AudioClip closeSound, openSound, seat;
    [Min(.1f)] public float closeSeconds = .52f, openSeconds = .32f;

    // Seven segments clockwise from the top, centre bar last.
    private static readonly int[] Digit = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
    private Quaternion portParked, starboardParked;
    private float lastContact, pressure, reading, closure, gain, front;
    private AudioSource valve;
    private Renderer[] panes;
    private MaterialPropertyBlock glass;
    private float condensation, sealedSeconds;
    private static readonly int Fog = Shader.PropertyToID("_Condensation");
    private bool inside, charging, leaving, complete;
    private int shown = -2;
    public int DisplaySeconds => shown;
    public float Closure => closure;

    private static readonly HashSet<SuitAirGauge> stations = new();
    private const float ShellRadius = 1.5f;

    private void OnEnable() => stations.Add(this);

    // The sliding door opens before the player leaves. Shelter ends at the sill,
    // independently of charging, tank level and the last station on the map.
    internal static bool Shelters(Vector3 position)
    {
        foreach (var station in stations)
        {
            var local = station.transform.InverseTransformPoint(position);
            if (local.y >= 0 && local.y <= 2.7f && local.z >= -1.31f &&
                local.x * local.x + local.z * local.z < ShellRadius * ShellRadius)
                return true;
        }
        return false;
    }

    private void Awake()
    {
        // The planet's baked paths predate the bell. Keep pursuing agents outside
        // its curved shell without blocking the player's passage through the door.
        if (!TryGetComponent<NavMeshObstacle>(out _))
        {
            var shell = gameObject.AddComponent<NavMeshObstacle>();
            shell.shape = NavMeshObstacleShape.Capsule;
            shell.center = Vector3.up * 1.3f;
            shell.height = 3f;
            shell.radius = ShellRadius;
            shell.carving = true;
            shell.carveOnlyStationary = false;
        }
        valve = SurfaceSound.Add(gameObject, "Equalize", 7f);
        glass = new MaterialPropertyBlock();
        panes = System.Array.FindAll(GetComponentsInChildren<MeshRenderer>(true),
            r => r.sharedMaterial && r.sharedMaterial.HasProperty(Fog));
        portParked = port.localRotation;
        starboardParked = starboard.localRotation;
        ShowTime(-1);
    }

    public void Visit(PlayerMovement player)
    {
        if (SceneSwap.OnSurface && (!ResetOxygen.LandingSupply || !ResetOxygen.LandingSupply.Connected ||
            !transform.IsChildOf(ResetOxygen.LandingSupply.transform))) return;
        // A suit overlaps the trigger before the back of the capsule clears the door.
        // Measure in metres along the actual doorway, including rotated prefab instances.
        Vector3 offset = player.transform.position - transform.position;
        front = Vector3.Dot(offset, -transform.forward);
        float side = Vector3.Dot(offset, transform.right);
        lastContact = Time.fixedTime;
        if (front > .57f || side * side + front * front > .78f * .78f)
        {
            if (inside) leaving = true;
            Disconnect();
            return;
        }
        if (leaving && front > .31f) return;
        if (!inside && front > .45f) return;
        leaving = false;
        inside = true;
        player.SetOxygenStation(transform.parent);
        player.ResetDistance();
        pressure = player.OxygenFraction;
        if (pressure >= 1f) complete = true;
        SetCharging(!complete && player.RefillSeconds > 0);
        ShowTime(complete ? 0 : charging ? Mathf.CeilToInt(player.RefillSeconds) : -1);
    }

    private void SetCharging(bool value)
    {
        if (charging == value) return;
        charging = value;
        if (!charging && closure > .6f && isActiveAndEnabled) Equalize(false);
        pilot.sharedMaterial = door.sharedMaterial = value ? filling : ready;
        track.Stop();
        if (value || closure > .02f) track.PlayOneShot(value ? closeSound : openSound, .63f);
    }

    private void Equalize(bool sealedIn)
    {
        valve.pitch = sealedIn ? .86f : 1.18f;
        valve.volume = sealedIn ? .48f : .34f;
        valve.Play();
    }

    private void SetMoisture(float value)
    {
        if (condensation == value) return;
        condensation = value;
        foreach (var pane in panes)
        {
            pane.GetPropertyBlock(glass);
            glass.SetFloat(Fog, value);
            pane.SetPropertyBlock(glass);
        }
    }

    private void Disconnect()
    {
        if (!inside) return;
        inside = false;
        complete = false;
        SetCharging(false);
        ShowTime(-1);
    }

    private void Update()
    {
        if (Time.fixedTime - lastContact > 2.5f * Time.fixedDeltaTime)
        {
            leaving = false;
            Disconnect();
        }
        // The initial pressure change clouds the cold glass, then the dry supply clears it.
        sealedSeconds = charging && closure >= .99f ? sealedSeconds + Time.deltaTime : 0;
        float film = sealedSeconds > 0 ? Mathf.Lerp(.94f, .12f, Mathf.InverseLerp(4, 13, sealedSeconds)) : 0;
        SetMoisture(Mathf.MoveTowards(condensation, film, Time.deltaTime * (charging ? .35f : .85f)));
        if (!inside && reading == 0 && closure == 0 && gain == 0) return;
        float dt = Time.deltaTime;
        reading = Mathf.MoveTowards(reading, inside ? pressure : 0f, dt * 1.55f);
        spindle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-130.5f, 130.5f, reading));

        float previous = closure;
        closure = Mathf.MoveTowards(closure, charging ? 1 : 0, dt / (charging ? closeSeconds : openSeconds));
        // A sprint or sudden reversal must clear the glass before the suit reaches it.
        if (!charging) closure = Mathf.Min(closure, Mathf.InverseLerp(.85f, .52f, front));
        if (previous != closure)
        {
            PositionDoors();
            if (closure == 1) Equalize(true);
            if (closure == 1 || closure == 0) track.PlayOneShot(seat, closure == 1 ? .63f : .36f);
        }

        gain = Mathf.MoveTowards(gain, charging ? 1 : 0, dt * (charging ? 3.5f : 5));
        airflow.volume = gain * Mathf.Lerp(.48f,.27f,pressure);
        if (gain > 0 && !airflow.isPlaying) airflow.Play();
        if (gain == 0 && airflow.isPlaying) airflow.Stop();
    }

    private void PositionDoors()
    {
        float t = Mathf.SmoothStep(0,1,closure);
        port.localRotation = Quaternion.Slerp(portParked, Quaternion.identity,t);
        starboard.localRotation = Quaternion.Slerp(starboardParked, Quaternion.identity,t);
    }

    private void ShowTime(int seconds)
    {
        seconds = Mathf.Clamp(seconds,-1,5999);
        if (shown == seconds) return;
        shown = seconds;
        Material lit = seconds == 0 ? ready : filling;
        int value = seconds / 60 * 100 + seconds % 60;
        for (int digit = 3; digit >= 0; digit--, value /= 10)
        {
            int mask = seconds < 0 ? 0 : Digit[value % 10];
            for (int i = 0; i < 7; i++)
                segments[digit*7+i].sharedMaterial = (mask & (1 << i)) != 0 ? lit : off;
        }
        segments[28].sharedMaterial = segments[29].sharedMaterial = seconds < 0 ? off : lit;
    }

    private void OnDisable()
    {
        stations.Remove(this);
        Disconnect();
        leaving = false;
        gain = reading = closure = 0;
        PositionDoors();
        spindle.localRotation = Quaternion.Euler(0,0,-130.5f);
        airflow.Stop();
        track.Stop();
        valve.Stop();
        SetMoisture(0);
    }
}
