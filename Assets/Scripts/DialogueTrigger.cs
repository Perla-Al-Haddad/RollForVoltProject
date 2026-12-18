using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DialogueTrigger : MonoBehaviour
{
    [Header("When To Trigger")]
    [Tooltip("For level intro briefings")]
    public bool playOnStart = false;
    public float startDelay = 0.75f;

    [Tooltip("Trigger On Player Enter")]
    public bool triggerOnPlayerEnter = true;
    public bool playOnce = true;

    [Tooltip("Interrupt Current")]
    public bool interruptCurrent = false;

    [Header("Dialogue Lines")]
    public List<DialogueLine> lines = new List<DialogueLine>();

    bool hasPlayed;

    void Start()
    {
        if (playOnStart)
            StartCoroutine(DelayedStartTrigger());
    }

    IEnumerator DelayedStartTrigger()
    {
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);

        TriggerDialogue();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!triggerOnPlayerEnter) return;
        if (playOnce && hasPlayed) return;

        Player player = other.GetComponentInParent<Player>();
        if (player == null || player.IsDead) return;

        TriggerDialogue();
    }

    public void TriggerDialogue()
    {
        if (playOnce && hasPlayed) return;
        if (DialogueManager.Instance == null)
        {
            return;
        }

        hasPlayed = true;
        DialogueManager.Instance.PlaySequence(lines, interruptCurrent);
    }
}