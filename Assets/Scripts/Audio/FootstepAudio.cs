using UnityEngine;

// FOOTSTEP AUDIO (on Omar)
// Triggered by: Omar moving on the ground (checked every frame).
// Does: plays the walking loop while he walks, fades it out when he stops,
//       and stays quiet while movement is locked (cutscenes, dialogue).
[RequireComponent(typeof(CharacterController))]
public class FootstepAudio : MonoBehaviour
{
    public AudioClip walkingClip;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Speed (m/s) above which the character counts as walking.")]
    public float minSpeed = 0.5f;
    [Tooltip("Seconds to fade in/out when starting or stopping.")]
    public float fadeTime = 0.12f;

    CharacterController controller;
    OmarController movement;
    AudioSource source;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        movement = GetComponent<OmarController>();

        source = gameObject.AddComponent<AudioSource>();
        source.clip = walkingClip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // Omar's own steps, not 3D
        source.volume = 0f;
    }

    void Update()
    {
        if (walkingClip == null) return;

        Vector3 flatVelocity = controller.velocity;
        flatVelocity.y = 0f;

        bool canMove = movement == null || movement.enabled;
        bool walking = canMove && controller.isGrounded && flatVelocity.magnitude > minSpeed;

        // Fade the volume up or down
        float targetVolume = walking ? volume : 0f;
        float step = fadeTime > 0f ? volume / fadeTime * Time.deltaTime : 1f;
        source.volume = Mathf.MoveTowards(source.volume, targetVolume, step);

        if (walking && !source.isPlaying)
        {
            // Continue where the loop stopped, so steps don't restart every time
            if (source.time > 0f) source.UnPause();
            else source.Play();
        }
        else if (!walking && source.isPlaying && source.volume <= 0f)
        {
            source.Pause();
        }
    }
}
