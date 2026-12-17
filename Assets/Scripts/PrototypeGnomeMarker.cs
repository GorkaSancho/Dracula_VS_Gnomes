using UnityEngine;

public sealed class PrototypeGnomeMarker : MonoBehaviour
{
    [SerializeField] private bool usesFirstMaze;

    public bool UsesFirstMaze
    {
        get { return usesFirstMaze; }
        set { usesFirstMaze = value; }
    }
}
