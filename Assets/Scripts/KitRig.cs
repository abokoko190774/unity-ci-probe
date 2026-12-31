using UnityEngine;

// Holds the footballer's pieces on their bones without letting a bone's scale near them.
//
// The pieces are children of one root whose world scale is one, and every frame each piece
// is put where its bone is. That is all. Parenting a piece straight to a bone looked
// simpler and was not: a Mixamo rig does not carry the same scale on every bone, and the
// sixteen pieces came out at sixteen sizes - a shirt of 0.43 m, a boot of 0.38 m, a head a
// third too big - with the man himself rendering at about two fifths of the size his own
// numbers claimed. A piece that is placed rather than parented has one size and it is the
// size it was drawn at.
//
// Sixteen transform writes a frame, twenty-two men: nothing, next to the draw calls the
// pieces themselves cost.
public class KitRig : MonoBehaviour
{
    public Transform[] pieces;
    public Transform[] bones;

    public void Bind(Transform[] p, Transform[] b)
    {
        pieces = p;
        bones = b;
    }

    void LateUpdate()
    {
        if (pieces == null || bones == null) return;
        int n = Mathf.Min(pieces.Length, bones.Length);
        for (int i = 0; i < n; i++)
        {
            Transform p = pieces[i], b = bones[i];
            if (p == null || b == null) continue;
            p.position = b.position;
            p.rotation = b.rotation;
        }
    }
}
