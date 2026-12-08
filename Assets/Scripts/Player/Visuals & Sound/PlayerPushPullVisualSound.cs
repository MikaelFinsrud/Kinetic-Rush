using UnityEngine;

public class PlayerPushPullVisualSound : MonoBehaviour
{
    [SerializeField] private PlayerPushPull playerPushPull;
    [SerializeField] private AudioSource pushAudioSource;
    [SerializeField] private AudioSource pullAudioSource;
    [SerializeField] private Animator handAnimator;

    private static readonly int s_pushTrigger = Animator.StringToHash("PUSH");
    private static readonly int s_pullTrigger = Animator.StringToHash("PULL");
    private static readonly int s_isPushing = Animator.StringToHash("isPushing");
    private static readonly int s_isPulling = Animator.StringToHash("isPulling");

    private void Start()
    {
        playerPushPull.OnPush += HandlePush;
        playerPushPull.OnPull += HandlePull;
        playerPushPull.OnStopPush += HandleStopPush;
        playerPushPull.OnStopPull += HandleStopPull;
    }

    private void HandleStopPull()
    {
        handAnimator.SetBool(s_isPulling, false);
    }

    private void HandleStopPush()
    {
        handAnimator.SetBool(s_isPushing, false);
    }

    private void HandlePull(bool isImpulse)
    {
        PlayFeedback(isImpulse, s_pullTrigger, s_isPulling, pullAudioSource);
    }

    private void HandlePush(bool isImpulse)
    {
        PlayFeedback(isImpulse, s_pushTrigger, s_isPushing, pushAudioSource);
    }

    private void PlayFeedback(bool isImpulse, int trigger, int active, AudioSource audioSource)
    {
        if (isImpulse)
        {
            handAnimator.SetTrigger(trigger);
            handAnimator.SetBool(active, true);
            audioSource.pitch = Random.Range(1.4f, 1.7f);
            audioSource.Play();
        }
        else
        {
            handAnimator.SetBool(active, true);
        }
    }
}
