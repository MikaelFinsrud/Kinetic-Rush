using UnityEngine;

// Optional override on a floor collider or its parent. Unmarked ground uses stone.
public sealed class SlideSurface : MonoBehaviour
{
    public enum Kind { Stone, Grass, Wood, Metal, Water }
    [SerializeField] private Kind _kind;
    public Kind Material => _kind;
}
