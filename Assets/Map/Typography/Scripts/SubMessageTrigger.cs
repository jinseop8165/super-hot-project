using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class SubMessageTrigger : MonoBehaviour
{
    enum Playback { Enter, Exit, SceneStart, Manual }

    [SerializeField, Tooltip("The scene's SubMessageSystem. Assigned automatically when added under it.")]
    SubMessageOverlay overlay;
    [SerializeField] Playback playback;
    [SerializeField] bool triggerOnce = true;
    [SerializeField] SubMessageOverlay.Message message = new();

    readonly HashSet<Collider> occupants = new();
    bool fired, firedThisVisit;

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        overlay = GetComponentInParent<SubMessageOverlay>();
    }

    void Start()
    {
        if (playback == Playback.SceneStart) PlayMessage();
    }

    [ContextMenu("Play Message")]
    public void PlayMessage()
    {
        if (!isActiveAndEnabled || (triggerOnce && fired) || overlay == null) return;
        if (overlay.Play(message)) firedThisVisit = fired = true;
    }

    void OnTriggerEnter(Collider other) => Track(other);
    void OnTriggerStay(Collider other) => Track(other);

    void Track(Collider other)
    {
        if (!isActiveAndEnabled || (playback != Playback.Enter && playback != Playback.Exit)) return;
        var player = other.GetComponentInParent<SuperhotPlayerIntro>();
        if (player == null || player.gameObject.scene != gameObject.scene) return;
        occupants.Add(other);
        if (playback == Playback.Enter && player.IsCameraReady && !firedThisVisit) PlayMessage();
    }

    void OnTriggerExit(Collider other)
    {
        if (!occupants.Remove(other) || occupants.Count > 0) return;
        firedThisVisit = false;
        if (playback == Playback.Exit &&
            other.GetComponentInParent<SuperhotPlayerIntro>() is SuperhotPlayerIntro player &&
            player.IsCameraReady)
            PlayMessage();
    }

    void OnDisable()
    {
        occupants.Clear();
        firedThisVisit = false;
    }

    void OnDrawGizmosSelected()
    {
        if (!TryGetComponent(out BoxCollider volume)) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.43f, 0.73f, 0.89f);
        Gizmos.DrawWireCube(volume.center, volume.size);
    }
}
