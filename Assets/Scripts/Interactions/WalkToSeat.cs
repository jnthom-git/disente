using System.Collections;
using UnityEngine;

// WALK TO SEAT (Day 1, the Tambay)
// Triggered by: Begin() from an event's On Finished (after the Tambay conversation).
//               SnapSeated() is called instead when a save is loaded.
// Does: the character walks to the spot in front of the seat, turns around and sits down.
public class WalkToSeat : MonoBehaviour
{
    public Animator character;
    public Transform seat;

    [Header("Animator states")]
    public string walkState = "Walk";
    public string sitState = "Sit";

    [Header("Movement")]
    [Tooltip("Walking speed (m/s). Match it to the walk animation so the feet don't slide.")]
    public float walkSpeed = 2.4f;
    [Tooltip("Degrees per second when turning.")]
    public float turnSpeed = 300f;
    [Tooltip("How far in front of the seat the character stands before sitting.")]
    public float standOffDistance = 0.7f;
    [Tooltip("Seconds to sit down.")]
    public float sitTime = 0.6f;
    [Tooltip("Pause before walking off.")]
    public float startDelay = 0.4f;

    bool started;
    public bool IsSeated { get; private set; }

    public void Begin()
    {
        if (!started && character != null && seat != null) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        started = true;
        Transform body = character.transform;
        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

        // 1. Walk to the spot in front of the seat
        Vector3 goal = Ground(seat.position + Flat(seat.forward) * standOffDistance);
        character.CrossFadeInFixedTime(walkState, 0.25f);
        while (Flat(goal - body.position).magnitude > 0.05f)
        {
            Vector3 toGoal = Flat(goal - body.position);
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(toGoal.normalized), turnSpeed * Time.deltaTime);

            // Only walk forward once he's roughly facing the way he's going
            float facing = Mathf.Clamp01(Vector3.Dot(Flat(body.forward).normalized, toGoal.normalized));
            Vector3 next = Vector3.MoveTowards(body.position, goal, walkSpeed * facing * Time.deltaTime);
            body.position = Ground(next);
            yield return null;
        }

        // 2. Turn around so his back is to the seat
        Quaternion seatedRotation = Quaternion.LookRotation(Flat(seat.forward).normalized);
        while (Quaternion.Angle(body.rotation, seatedRotation) > 1f)
        {
            body.rotation = Quaternion.RotateTowards(body.rotation, seatedRotation, turnSpeed * 0.8f * Time.deltaTime);
            yield return null;
        }
        body.rotation = seatedRotation;

        // 3. Sit back onto the seat
        character.CrossFadeInFixedTime(sitState, sitTime);
        Vector3 from = body.position;
        for (float t = 0f; t < sitTime; t += Time.deltaTime)
        {
            body.position = Vector3.Lerp(from, seat.position, Mathf.SmoothStep(0f, 1f, t / sitTime));
            yield return null;
        }
        body.position = seat.position;
        IsSeated = true;
    }

    // Puts the character straight on the seat, already sitting (used when loading a save)
    public void SnapSeated()
    {
        if (character == null || seat == null) return;
        StopAllCoroutines();
        started = true;
        character.gameObject.SetActive(true);
        character.transform.SetPositionAndRotation(seat.position, Quaternion.LookRotation(Flat(seat.forward).normalized));
        character.Play(sitState, 0, 1f);
        IsSeated = true;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    // Puts a point on the terrain surface
    Vector3 Ground(Vector3 point)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null) point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
        return point;
    }

    // Blue markers in the Scene view: the seat and the standing spot
    void OnDrawGizmos()
    {
        if (seat == null) return;
        Vector3 forward = Flat(seat.forward).normalized;
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(seat.position, 0.25f);
        Gizmos.DrawLine(seat.position, seat.position + forward);
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.4f);
        Gizmos.DrawWireSphere(seat.position + forward * standOffDistance, 0.2f);
    }
}
