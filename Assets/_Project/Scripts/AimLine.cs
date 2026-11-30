using UnityEngine;

/// <summary>
/// The aim help: a row of glowing dots that shows where the cannonball will
/// fly, including bounces off the side walls.
///
/// It adapts to the child (GameSession.EffectiveAimHelp):
///
///     0  full trajectory   - for beginners
///     1  short aim line    - only the first stretch
///     2  none              - for children who do not need it any more
///
/// It also finds the brick the barrel currently points at. That brick gets
/// an outline (no answer is shown!) and is written into the teacher log as
/// the "first aim target".
///
/// How it works: Physics.SphereCast pushes an invisible ball along the path
/// and reports what it would hit first. On a wall the direction is mirrored
/// (Vector3.Reflect) and the cast continues.
/// </summary>
public class AimLine : MonoBehaviour
{
    [Tooltip("Material of the dots (bright, so it glows).")]
    public Material dotMaterial;

    [Tooltip("Distance between two dots, in units.")]
    public float spacing = 0.42f;

    public float dotSize = 0.11f;
    public int maxDots = 60;
    public int maxBounces = 3;

    [Tooltip("Length of the short aim line (aim help step 1), in units.")]
    public float shortLength = 2.3f;

    /// <summary>The brick that would be hit first, or null.</summary>
    public Brick Target { get; private set; }

    Transform[] dots;
    Brick outlined;

    // The cannon (layer 1) and the balls (layer 2) must not block the cast.
    const int Mask = ~((1 << 1) | (1 << 2));

    void Awake()
    {
        dots = new Transform[maxDots];

        for (int i = 0; i < maxDots; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Aim Dot";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            dot.transform.localScale = Vector3.one * dotSize;

            Renderer r = dot.GetComponent<Renderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            dot.SetActive(false);
            dots[i] = dot.transform;
        }
    }

    /// <summary>Calculates the path and draws as much of it as "helpLevel" allows.</summary>
    public void Show(Vector3 origin, Vector3 direction, int helpLevel)
    {
        origin.z = 0f;
        direction.z = 0f;
        direction.Normalize();

        Target = null;
        int used = 0;
        float travelled = 0f;
        float nextDot = spacing * 1.4f;                 // first dot a little in front of the muzzle
        float drawLimit = helpLevel == 0 ? 1000f : (helpLevel == 1 ? shortLength : 0f);

        Vector3 position = origin;

        for (int bounce = 0; bounce <= maxBounces; bounce++)
        {
            float length = 30f;
            bool hitSomething = Physics.SphereCast(position, PlayArea.BallRadius * 0.98f, direction,
                out RaycastHit hit, length, Mask, QueryTriggerInteraction.Ignore);

            if (hitSomething)
                length = hit.distance;

            // place the dots of this stretch
            while (nextDot <= travelled + length && used < maxDots && nextDot <= drawLimit)
            {
                Transform dot = dots[used++];
                dot.position = position + direction * (nextDot - travelled) + Vector3.back * 0.5f;
                dot.gameObject.SetActive(true);
                nextDot += spacing;
            }

            travelled += length;

            if (!hitSomething)
                break;

            Brick brick = hit.collider.GetComponentInParent<Brick>();
            if (brick != null)
            {
                Target = brick;
                break;
            }

            // a wall: mirror the direction and go on
            position = position + direction * length;
            direction = Vector3.Reflect(direction, hit.normal);
            direction.z = 0f;
            direction.Normalize();
            position += direction * 0.02f;
        }

        for (int i = used; i < maxDots; i++)
            if (dots[i].gameObject.activeSelf)
                dots[i].gameObject.SetActive(false);

        // Outline on the aimed brick - only while some aim help is on.
        Brick wanted = helpLevel < 2 ? Target : null;
        if (outlined != wanted)
        {
            if (outlined != null) outlined.SetAimed(false);
            if (wanted != null) wanted.SetAimed(true);
            outlined = wanted;
        }
    }

    /// <summary>
    /// The brick a ball fired from "origin" along "direction" would touch
    /// first (bouncing off the side walls on the way), or null. Draws nothing.
    /// </summary>
    public Brick FirstBrick(Vector3 origin, Vector3 direction)
    {
        origin.z = 0f;
        direction.z = 0f;
        direction.Normalize();

        for (int bounce = 0; bounce <= maxBounces; bounce++)
        {
            if (!Physics.SphereCast(origin, PlayArea.BallRadius, direction, out RaycastHit hit, 30f, Mask, QueryTriggerInteraction.Ignore))
                return null;

            Brick brick = hit.collider.GetComponentInParent<Brick>();
            if (brick != null)
                return brick;

            origin += direction * hit.distance;
            direction = Vector3.Reflect(direction, hit.normal);
            direction.z = 0f;
            direction.Normalize();
            origin += direction * 0.02f;
        }

        return null;
    }

    public void Hide()
    {
        if (dots != null)
            foreach (Transform dot in dots)
                if (dot != null && dot.gameObject.activeSelf)
                    dot.gameObject.SetActive(false);

        if (outlined != null)
            outlined.SetAimed(false);

        outlined = null;
        Target = null;
    }
}
