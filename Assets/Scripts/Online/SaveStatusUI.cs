using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LostKingdom.Online
{
    /// <summary>
    /// Small line at the top of the screen that says where the progress is: saved in the cloud, only on this device, or
    /// failed. Success fades away after a moment; problems stay visible until they are solved.
    /// </summary>
    public sealed class SaveStatusUI : MonoBehaviour
    {
        PlayerSessionManager session;
        CanvasGroup group; TMP_Text label; Image mark;
        float hideAt; string notice; float noticeUntil;

        internal void Bind(PlayerSessionManager owner)
        {
            session = owner;
            var canvas = UIKit.CreateCanvas(transform, "Save status", 850);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            group = canvas.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = group.interactable = false;
            var pill = UIKit.Image(canvas.transform, UIKit.PillSprite(), new Color(.03f, .035f, .035f, .78f), "Pill");
            UIKit.PlacePivot(pill.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -18), new Vector2(640, 40));
            mark = UIKit.Image(pill.transform, UIKit.DiamondSprite(), UIKit.Gold, "Mark"); UIKit.PlacePivot(mark.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(18, 0), new Vector2(16, 16));
            label = UIKit.Text(pill.transform, "", 19, UIKit.TextMain, TextAlignmentOptions.Center); UIKit.Stretch(label.rectTransform, pill.transform); label.rectTransform.offsetMin = new Vector2(38, 0); label.rectTransform.offsetMax = new Vector2(-18, 0);
            session.Saves.StateChanged += OnState;
            session.Saves.MergedFromOtherDevice += () => { notice = "Progress from your other device was added"; noticeUntil = Time.unscaledTime + 5; };
        }

        public static string Describe(FirestoreSaveManager saves)
        {
            switch (saves.State)
            {
                case FirestoreSaveManager.SaveState.Saving: return "Saving...";
                case FirestoreSaveManager.SaveState.Saved: return saves.Pending ? "Changes waiting to be saved" : "Progress saved to the cloud";
                case FirestoreSaveManager.SaveState.WaitingForConnection: return "No connection: progress is kept on this device only";
                case FirestoreSaveManager.SaveState.Failed: return saves.FailureMessage;
                default: return "";
            }
        }

        void OnState(FirestoreSaveManager.SaveState state) { if (state == FirestoreSaveManager.SaveState.Saved) hideAt = Time.unscaledTime + 2.5f; }

        void Update()
        {
            var state = session.Saves.State;
            bool problem = state == FirestoreSaveManager.SaveState.WaitingForConnection || state == FirestoreSaveManager.SaveState.Failed;
            bool noticing = Time.unscaledTime < noticeUntil;
            bool show = problem || noticing || state == FirestoreSaveManager.SaveState.Saving || (state == FirestoreSaveManager.SaveState.Saved && Time.unscaledTime < hideAt);
            if (show)
            {
                label.text = noticing ? notice : Describe(session.Saves);
                mark.color = state == FirestoreSaveManager.SaveState.Failed ? UIKit.Danger : problem ? UIKit.Gold : UIKit.Magic;
            }
            group.alpha = Mathf.MoveTowards(group.alpha, show && SceneFlow.Alpha < .5f ? 1 : 0, Time.unscaledDeltaTime * 3);
        }
    }
}
