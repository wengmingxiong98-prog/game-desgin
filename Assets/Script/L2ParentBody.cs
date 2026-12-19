using UnityEngine;

// Level 2 parents' movement body = the player's Level 2 capsule (L2PlayerPhysics): same size, same feet line.
// Doorways must therefore be passable by the player's capsule (see HouseArrest > L2 > Restore TV Room Doorway).
public static class L2ParentBody
{
    public static Vector2 Size => L2PlayerPhysics.WorldSize;
    public static Vector2 Offset => L2PlayerPhysics.WorldOffset;
}
