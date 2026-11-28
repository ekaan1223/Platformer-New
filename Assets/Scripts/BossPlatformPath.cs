using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Transform, Gizmos, etc.)

// BOSS PLATFORM PATH
// The path of ONE round of the boss fight: the spots where platforms rise out of the ground, in order.
// Every CHILD of this object is one spot (the top-middle of a platform). The first child rises first.
// Because the spots are placed by hand (not thrown by physics), the path can never block itself.
//
// Two ways to make the spots:
//   1. By hand: add empty children and move them where you want.
//   2. Automatically: fill in "Generator" below, right-click the component header > "Generate Points".
//      Step Height 0   = a flat, straight path toward the boss (lineer).
//      Step Height > 0 = a climbing path, every platform higher than the one before (yukarı doğru).
//      The path goes in the direction of this object's blue arrow (forward).
//
// Select the object to see the path in the Scene view: green = fine, red = too far / too high to jump.

public class BossPlatformPath : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Generator (right-click the header > Generate Points)")]
    [Tooltip("How many platforms the generated path has.")]
    [SerializeField, Min(1)] private int generateCount = 6;
    [Tooltip("Forward distance between two platforms (meters).")]
    [SerializeField, Min(0.1f)] private float stepDistance = 2.5f;
    [Tooltip("How much higher each platform is than the one before. 0 = flat path, more = climbing path.")]
    [SerializeField] private float stepHeight = 0f;
    [Tooltip("Platforms move left/right by this much, every second one to the other side (0 = a straight line).")]
    [SerializeField, Min(0f)] private float zigzagWidth = 0f;

    [Header("Jump check (only for the coloured Scene view lines)")]
    [Tooltip("The highest step the player can make (jump + double jump). Higher steps are drawn red.")]
    [SerializeField, Min(0.1f)] private float maxReachableHeight = 1.8f;
    [Tooltip("The longest gap the player can jump. Longer gaps are drawn red.")]
    [SerializeField, Min(0.1f)] private float maxReachableDistance = 4f;

    private Transform[] points; // the children, saved once in Awake so we don't ask for them again and again

    // How many spots this path has.
    public int Count
    {
        get
        {
            if (points == null) CachePoints();
            return points.Length;
        }
    }

    // The world position of spot number 'index'.
    public Vector3 GetPoint(int index)
    {
        if (points == null) CachePoints();
        return points[index].position;
    }

    // The world rotation of spot number 'index' (the platform turns the same way as the spot).
    public Quaternion GetRotation(int index)
    {
        if (points == null) CachePoints();
        return points[index].rotation;
    }

    // Awake runs once, when the object is created: remember the children.
    private void Awake()
    {
        CachePoints();
    }

    // Saves the children into the 'points' array (in Hierarchy order).
    private void CachePoints()
    {
        points = new Transform[transform.childCount];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = transform.GetChild(i);
        }
    }

    // Right-click the component header > "Generate Points": deletes this path's OLD children and makes new ones.
    // (Only the empty spot objects under this path are replaced, never any asset.)
    [ContextMenu("Generate Points")]
    private void GeneratePoints()
    {
        // Remove the old spots first (backwards, so removing doesn't skip the next one).
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject old = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old); // in the editor (not playing) an object must be removed right away
        }

        // Make the new spots, one step forward (and maybe up / to the side) each time.
        for (int i = 0; i < generateCount; i++)
        {
            float side = 0f;
            if (zigzagWidth > 0f)
            {
                if (i % 2 == 0) side = -zigzagWidth * 0.5f; // even ones a bit to the left
                else side = zigzagWidth * 0.5f;             // odd ones a bit to the right
            }

            GameObject point = new GameObject("Platform " + (i + 1));
            point.transform.SetParent(transform, false);   // false = the position below is LOCAL (relative to this path)
            point.transform.localPosition = new Vector3(side, stepHeight * (i + 1), stepDistance * (i + 1));
        }

        CachePoints();
    }

    // Scene view (select the path): a line through the spots, green if the jump is possible, red if not.
    private void OnDrawGizmosSelected()
    {
        Vector3 previous = transform.position; // the line starts at the path object itself (put it where the player starts)

        for (int i = 0; i < transform.childCount; i++)
        {
            Vector3 current = transform.GetChild(i).position;

            Vector3 flat = current - previous;
            float height = flat.y;
            flat.y = 0f;

            bool tooHigh = height > maxReachableHeight;
            bool tooFar = flat.magnitude > maxReachableDistance;
            if (tooHigh || tooFar) Gizmos.color = Color.red;
            else Gizmos.color = Color.green;

            Gizmos.DrawLine(previous, current);
            Gizmos.DrawWireCube(current, new Vector3(1f, 0.1f, 1f)); // roughly where the platform top will be
            previous = current;
        }
    }
}
