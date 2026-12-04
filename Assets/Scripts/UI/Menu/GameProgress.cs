using UnityEngine;

namespace SilentSuns.Menu
{
    public static class GameProgress
    {
        public const string SurveyBriefedKey = "SilentSuns.Progress.FirstSurveyOpened";
        public enum SurveyOrders { Undelivered, Pending, Archived }
        public static SurveyOrders Orders => (SurveyOrders)PlayerPrefs.GetInt(SurveyBriefedKey, 0);
        public static void SetOrders(SurveyOrders state)
        {
            PlayerPrefs.SetInt(SurveyBriefedKey, (int)state);
            PlayerPrefs.Save();
        }

        public static bool HasCompletedGame => PlayerPrefs.GetInt("SilentSuns.Progress.Completed", 0) == 1;

        // This flag survives new surveys and restarts. It does not save a survey in progress.
        public static void MarkCompleted()
        {
            PlayerPrefs.SetInt("SilentSuns.Progress.Completed", 1);
            PlayerPrefs.Save();
        }
    }
}
