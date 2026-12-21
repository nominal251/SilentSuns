using UnityEngine;
using SilentSuns.Menu;

public class CryoStation : MonoBehaviour
{
    public PlanetManager planetManager;
    public Button cryoButton;
    public BlinkyLight blinkyLight;
    public string victoryScene;

    private bool wasComplete;
    private void Start()
    {
        if (cryoButton) cryoButton.SetConsoleAvailability(() => this && planetManager && SystemComplete(), "CRYO LOCKED");
    }

    void Update()
    {
        // A held key must file the last system only once while the ship fades out.
        if (TerminalTransition.IsActive) return;
        bool complete = SystemComplete();

        // Only touch the light when the state changes
        if (complete != wasComplete)
        {
            blinkyLight.blink = complete;
            wasComplete = complete;
        }

        if (complete && cryoButton.activated)
        {
            // AdvanceToNextSystem clears every scan and deactivates the old contacts.
            SurveyReceiptData.File(planetManager.currentSystem, planetManager.planets);
            if (planetManager.HasNextSystem)
                planetManager.AdvanceToNextSystem();
            else
            {
                TerminalTransition.LoadScene(victoryScene);
            }
        }
    }

    public bool SystemComplete() => SurveyGuidance.SystemComplete(planetManager);
}
