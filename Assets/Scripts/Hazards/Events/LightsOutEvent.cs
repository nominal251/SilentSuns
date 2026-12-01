using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class LightsOutEvent : MonoBehaviour, IGameEventSequence
{
    [Header("Lights")]
    [SerializeField] private List<Light> lightsToRemove;
    [SerializeField] private GameObject playerFlashlight;

    [Range(0f, 100f)][SerializeField] private float eventChance = 100f;

    [Header("Cooldown")]
    [SerializeField] private float lightsOutTime = 20f;
    [SerializeField] private float eventCooldown = 20f;


    [Header("Random Settings")]
    private bool hasStarted;
    private bool onCooldown;

    private void ToggleLights(bool state)
    {
        if (state)
        {
            foreach (Light light in lightsToRemove)
            {
                light.enabled = true;
            }
            playerFlashlight.SetActive(false);
        }
        else
        {
            foreach (Light light in lightsToRemove)
            {
                light.enabled = false;
            }
            playerFlashlight.SetActive(true);
        }
    }

    private void StartTimedevent()
    {
        ToggleLights(false);
        StartCoroutine(LightsOutTimer());
    }

    private IEnumerator LightsOutTimer()
    {
        yield return new WaitForSeconds(lightsOutTime);
        if (onCooldown)
        {
            Debug.LogWarning("[EMP Event] Sequence is on cooldown");
            yield break;
        }
        ToggleLights(true);
    }

    //Begins the cube event and starts its lifetime
    public void Begin(GameEventContext context)
    {
        if (hasStarted)
        {
            Debug.LogWarning("[EMP Event] Sequence was already started");
            return;
        }

        hasStarted = true;

        Debug.Log("[EMP Event] Sequence started");

        StartCoroutine(LightsOutTimer());
        StartCooldown();
    }

    private void StartCooldown()
    {
        onCooldown = true;
        StartCoroutine(CooldownTimer());
    }

    private IEnumerator CooldownTimer()
    {
        yield return new WaitForSeconds(eventCooldown);
        onCooldown = false;
    }
}