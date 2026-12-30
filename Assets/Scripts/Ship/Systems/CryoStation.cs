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
        if (TerminalTransition.IsActive || transferring || TerminalPause.BlocksGameplayInput || !SceneSwap.IsIdle) return;
        bool complete = SystemComplete();

        // Only touch the light when the state changes
        if (complete != wasComplete)
        {
            blinkyLight.blink = complete;
            wasComplete = complete;
        }

        if (complete && cryoButton.activated)
        {
            var game = TerminalGameSession.Manager;
            game.MarkCatalogReady();
            if (!game.CatalogSubmitted && !game.SubmitCatalog()) return;
            if (!game.EnterCryosleep()) return;

            // AdvanceToNextSystem clears every scan and deactivates the old contacts.
            SurveyReceiptData.File(planetManager.currentSystem, planetManager.planets);
            if (planetManager.HasNextSystem)
                StartCoroutine(Transfer());
            else
            {
                TerminalGameSession.EndRun();
                if (!planetManager.DebugSurveyUsed) GameProgress.MarkCompleted();
                TerminalTransition.LoadScene(victoryScene);
            }
        }
    }

    bool transferring;
    System.Collections.IEnumerator Transfer(){
        transferring=true;
        SurveyFeedback.Tone(this,"cryo");
        yield return new WaitForSeconds(.38f);
        var cover=new GameObject("Chamber shutter",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
        var canvas=cover.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
        TerminalUI.Panel("Blackout",cover.transform,0,0,1,1,Color.black);
        var opacity=cover.GetComponent<CanvasGroup>();
        for(float t=0;t<1;t+=Time.deltaTime){opacity.alpha=Mathf.SmoothStep(0,1,t);yield return null;}
        opacity.alpha=1;planetManager.AdvanceToNextSystem();
        TerminalGameSession.FinishInPlaceCryosleep();
        yield return new WaitForSeconds(.79f);
        for(float t=0;t<1;t+=Time.deltaTime){opacity.alpha=1-Mathf.SmoothStep(0,1,t);yield return null;}
        Destroy(cover);transferring=false;
    }
    public bool SystemComplete() => !transferring && SurveyGuidance.HasCryoCharge && SurveyGuidance.SystemComplete(planetManager);
}
