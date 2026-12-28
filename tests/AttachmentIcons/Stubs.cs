namespace UnityEngine;

internal struct Vector3(float x, float y, float z)
{
    public float x = x;
    public float y = y;
    public float z = z;
}

internal struct Quaternion(float x, float y, float z, float w)
{
    public float x = x;
    public float y = y;
    public float z = z;
    public float w = w;
}

internal sealed class Sprite { }

internal sealed class Transform
{
    private static int _nextId;
    private readonly int _id = ++_nextId;
    private Vector3 _position;
    private Quaternion _rotation = new(0f, 0f, 0f, 1f);
    internal bool Destroyed;
    internal Vector3 localPosition
    {
        get { if (Destroyed) throw new InvalidOperationException("Destroyed mount accessed."); return _position; }
        set { if (Destroyed) throw new InvalidOperationException("Destroyed mount accessed."); _position = value; }
    }
    internal Quaternion localRotation
    {
        get { if (Destroyed) throw new InvalidOperationException("Destroyed mount accessed."); return _rotation; }
        set { if (Destroyed) throw new InvalidOperationException("Destroyed mount accessed."); _rotation = value; }
    }
    internal int GetInstanceID() => _id;
    public static bool operator ==(Transform first, Transform second)
    {
        var firstNull = ReferenceEquals(first, null) || first.Destroyed;
        var secondNull = ReferenceEquals(second, null) || second.Destroyed;
        return firstNull || secondNull ? firstNull == secondNull : ReferenceEquals(first, second);
    }
    public static bool operator !=(Transform first, Transform second) => !(first == second);
    public override bool Equals(object other) => ReferenceEquals(this, other);
    public override int GetHashCode() => _id;
}
