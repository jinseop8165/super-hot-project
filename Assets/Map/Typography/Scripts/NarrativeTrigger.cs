using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class NarrativeTrigger : MonoBehaviour
{
    enum Playback { Enter, Exit, SceneStart, Manual }

    [SerializeField] NarrativeTypography controller;
    [SerializeField] Playback playback;
    [SerializeField] MapMessage message = new MapMessage();
    [SerializeField] bool once = true;
    [SerializeField, Min(0)] float cooldown = 3;
    readonly HashSet<Collider> occupants = new();
    bool fired, firedThisVisit;
    float nextTime;

    void Start()
    {
        if (playback == Playback.SceneStart) PlayMessage();
    }

    [ContextMenu("Play Message")]
    public void PlayMessage()
    {
        if (!isActiveAndEnabled || once && fired || Time.unscaledTime < nextTime) return;
        if (controller == null || !controller.Enqueue(message, null)) return;
        firedThisVisit = fired = true;
        nextTime = Time.unscaledTime + cooldown;
    }

    void OnTriggerEnter(Collider other) => Check(other);
    void OnTriggerStay(Collider other) => Check(other);

    void Check(Collider other)
    {
        if (playback != Playback.Enter && playback != Playback.Exit) return;
        var player = other.GetComponentInParent<SuperhotPlayerIntro>();
        if (player == null || player.gameObject.scene != gameObject.scene) return;
        occupants.Add(other);
        if (playback == Playback.Enter && player.IsCameraReady && !firedThisVisit)
            PlayMessage();
    }

    void OnTriggerExit(Collider other)
    {
        if (!occupants.Remove(other) || occupants.Count != 0) return;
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
        if (!TryGetComponent(out BoxCollider box)) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
