using UnityEngine;

// Place on a walkable collider or the root of a structure with a shared surface.
[DisallowMultipleComponent]
public sealed class FootstepSurface : MonoBehaviour
{
    public enum Kind { Metal, Ice, Snow, Sand, Stone }
    [SerializeField] private Kind material;
    public Kind Material => material;
}
