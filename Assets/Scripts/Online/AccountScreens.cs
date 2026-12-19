using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LostKingdom.Online
{
    /// <summary>
    /// Login, registration, password reset and "choose a username" panels shown over the title scene, plus the loading
    /// panel used while Firebase answers. Built with UIKit so they match the other menus.
    /// </summary>
    public sealed class AccountScreens : MonoBehaviour
    {
        sealed class Form
        {
            public GameObject panel; public TMP_InputField[] fields; public TMP_Text message; public Button submit; public Selectable[] others; public Action run;
        }

        PlayerSessionManager session;
        Action onReady;
        Transform root;
        Form login, register, reset, username, current;
        GameObject loading; TMP_Text loadingText;
        bool working;

        public bool Open => current != null || (loading && loading.activeSelf);

        public static AccountScreens Create(Transform canvasRoot, Action onReady)
        {
            var screens = canvasRoot.gameObject.AddComponent<AccountScreens>();
            screens.session = PlayerSessionManager.Instance; screens.root = canvasRoot; screens.onReady = onReady;
            screens.Build();
            return screens;
        }

        // ---------------- flow ----------------
        /// <summary>Signs the last player in again if possible, otherwise shows the login screen.</summary>
        public async void Begin()
        {
            if (working) return;
            if (session.State != PlayerSessionManager.SessionState.Unresolved)
            {
                bool expired = session.Expired;
                Show(session.State == PlayerSessionManager.SessionState.NeedsUsername ? username : login, expired ? "Your session has ended. Log in again to keep saving online. Nothing on this device was lost." : "");
                return;
            }
            var result = await Work("Opening your chronicle...", session.Restore);
            if (!this) return;
            Route(result);
        }

        void Route(OnlineResult result)
        {
            if (session.CanPlay) { Hide(); onReady?.Invoke(); }
            else if (session.State == PlayerSessionManager.SessionState.NeedsUsername) Show(username, result.Message);
            else Show(login, result.Message);
        }

        public void Hide() { if (current != null) current.panel.SetActive(false); current = null; loading.SetActive(false); }

        void Show(Form form, string message = "", bool good = false)
        {
            Hide();
            current = form; form.panel.SetActive(true);
            SetMessage(form, message, good);
            if (form.fields.Length > 0) form.fields[0].Select();
        }

        static void SetMessage(Form form, string text, bool good = false) { form.message.text = text ?? ""; form.message.color = good ? UIKit.Magic : UIKit.Danger; }

        /// <summary>Shows the loading panel while a request runs and ignores every further click until it has finished.</summary>
        async Task<OnlineResult> Work(string text, Func<Task<OnlineResult>> action)
        {
            working = true;
            var form = current; if (form != null) form.panel.SetActive(false);
            loadingText.text = text; loading.SetActive(true);
            try { return await action(); }
            catch (Exception e) { Debug.LogException(e); return new OnlineResult(OnlineFailure.Busy, "Something went wrong. Please try again."); }
            finally
            {
                working = false;
                if (this) { loading.SetActive(false); if (form != null && current == form) form.panel.SetActive(true); }
            }
        }

        async void Submit(Form form, string text, Func<Task<OnlineResult>> action)
        {
            if (working || !session.Configured) return;
            SetMessage(form, "");
            var result = await Work(text, action);
            if (!this) return;
            if (session.CanPlay) ClearPasswords();
            if (result.Ok || session.CanPlay || (session.State == PlayerSessionManager.SessionState.NeedsUsername && form != username)) Route(result);
            else SetMessage(form, result.Message);
        }

        void DoLogin() => Submit(login, "Opening your chronicle...", () => session.Login(login.fields[0].text, login.fields[1].text));

        void DoRegister()
        {
            if (register.fields[2].text != register.fields[3].text) { SetMessage(register, "The two passwords do not match."); return; }
            Submit(register, "Writing your name in the chronicle...", () => session.Register(register.fields[0].text, register.fields[1].text, register.fields[2].text));
        }

        void DoUsername() => Submit(username, "Writing your name in the chronicle...", () => session.ChooseUsername(username.fields[0].text));

        async void DoReset()
        {
            if (working || !session.Configured) return;
            string problem = AccountRules.Email(reset.fields[0].text);
            if (problem != null) { SetMessage(reset, problem); return; }
            var result = await Work("Sending the message...", () => session.Auth.SendPasswordReset(reset.fields[0].text));
            if (!this) return;
            if (result.Ok) Show(login, "If this email has an account, a message with a reset link is on its way.", true);
            else SetMessage(reset, result.Message);
        }

        async void LeaveAccount()
        {
            if (working) return;
            await Work("Logging out...", async () => { await session.Logout(); return OnlineResult.Success; });
            if (this) Show(login);
        }

        void ClearPasswords() { login.fields[1].text = register.fields[2].text = register.fields[3].text = ""; }

        void Update()
        {
            if (current == null || working || Keyboard.current == null) return;
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                // Enter on a selected button already clicks that button.
                var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                if (selected && selected.GetComponent<TMP_InputField>() && current.submit.interactable) current.run();
            }
            else if (Keyboard.current.tabKey.wasPressedThisFrame) NextField(Keyboard.current.shiftKey.isPressed ? -1 : 1);
        }

        void NextField(int step)
        {
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            int n = current.fields.Length, at = Array.FindIndex(current.fields, f => f.gameObject == selected);
            if (n > 0) current.fields[at < 0 ? 0 : (at + step + n) % n].Select();
        }

        // ---------------- panels ----------------
        void Build()
        {
            const TMP_InputField.ContentType plain = TMP_InputField.ContentType.Standard, mail = TMP_InputField.ContentType.EmailAddress, secret = TMP_InputField.ContentType.Password;

            login = BuildForm("WELCOME BACK", session.Configured ? "Log in to continue your journey." : "Online accounts are not set up in this version of the game.", 650, "Log in", DoLogin,
                ("Email", mail, 254), ("Password", secret, 128));
            if (session.Configured)
                login.others = new Selectable[] { Link(login, "Create an account", -150, 300, () => Show(register)), Link(login, "Forgot password", 165, 270, () => Show(reset)) };
            else
            {
                login.submit.interactable = false;
                foreach (var f in login.fields) f.interactable = false;
                Link(login, "Play on this device", 0, 420, () => { if (session.PlayOnThisDevice()) { Hide(); onReady?.Invoke(); } });
            }

            register = BuildForm("NEW ADVENTURER", "Your username is unique and cannot be changed later.", 850, "Register", DoRegister,
                ("Username", plain, 20), ("Email", mail, 254), ("Password", secret, 128), ("Confirm password", secret, 128));
            Hint(register, 1, AccountRules.EmailHint, 1); Hint(register, 2, AccountRules.PasswordHint, 2);
            Link(register, "I already have an account", 0, 420, () => Show(login));

            reset = BuildForm("FORGOTTEN PASSWORD", "We will email you a link to choose a new one.", 560, "Send link", DoReset, ("Email", mail, 254));
            Link(reset, "Back to login", 0, 420, () => Show(login));

            username = BuildForm("CHOOSE YOUR NAME", "One step left: the name other chronicles cannot use.", 560, "Continue", DoUsername, ("Username", plain, 20));
            Link(username, "Use another account", 0, 420, LeaveAccount);

            var panel = UIKit.Panel(root, "Account loading"); UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(640, 220));
            loadingText = UIKit.Text(panel.transform, "", 30, UIKit.TextMain, TextAlignmentOptions.Center); UIKit.Place(loadingText.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 34), new Vector2(580, 50));
            var spinner = UIKit.Image(panel.transform, UIKit.DiamondSprite(), UIKit.Gold, "Spinner"); UIKit.Place(spinner.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -42), new Vector2(34, 34));
            spinner.gameObject.AddComponent<Spinner>();
            loading = panel.gameObject; loading.SetActive(false);
        }

        Form BuildForm(string heading, string intro, float height, string action, Action run, params (string label, TMP_InputField.ContentType type, int limit)[] inputs)
        {
            var form = new Form { run = run, fields = new TMP_InputField[inputs.Length] };
            var panel = UIKit.Panel(root, heading); form.panel = panel.gameObject;
            UIKit.Place(panel.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(760, height));
            var top = new Vector2(.5f, 1);
            var title = UIKit.Text(panel.transform, heading, 40, UIKit.Gold, TextAlignmentOptions.Center, UIKit.TitleFont); title.characterSpacing = 8;
            UIKit.PlacePivot(title.rectTransform, top, top, new Vector2(0, -34), new Vector2(700, 54));
            var rule = UIKit.Image(panel.transform, UIKit.Divider(), new Color(.87f, .73f, .45f, .8f)); UIKit.PlacePivot(rule.rectTransform, top, top, new Vector2(0, -90), new Vector2(420, 20));
            var sub = UIKit.Text(panel.transform, intro, 23, UIKit.TextDim, TextAlignmentOptions.Center); sub.fontStyle = FontStyles.Italic;
            UIKit.PlacePivot(sub.rectTransform, top, top, new Vector2(0, -116), new Vector2(680, 36));
            for (int i = 0; i < inputs.Length; i++)
            {
                form.fields[i] = UIKit.Input(panel.transform, inputs[i].label, inputs[i].type, inputs[i].limit);
                UIKit.PlacePivot((RectTransform)form.fields[i].transform.parent, top, top, new Vector2(0, -168 - i * 98), new Vector2(560, 84));
            }
            float y = -168 - inputs.Length * 98;
            form.message = UIKit.Text(panel.transform, "", 22, UIKit.Danger, TextAlignmentOptions.Center);
            UIKit.PlacePivot(form.message.rectTransform, top, top, new Vector2(0, y), new Vector2(660, 62));
            form.submit = UIKit.Button(panel.transform, action, () => run(), new Vector2(420, 60), true);
            UIKit.PlacePivot((RectTransform)form.submit.transform, top, top, new Vector2(0, y - 70), new Vector2(420, 60));
            form.panel.SetActive(false);
            return form;
        }

        /// <summary>Adds a note under a field and moves everything below it down.</summary>
        void Hint(Form form, int field, string text, int lines)
        {
            float room = 4 + lines * 25; var top = new Vector2(.5f, 1);
            var row = (RectTransform)form.fields[field].transform.parent;
            var hint = UIKit.Text(form.panel.transform, text, 20, UIKit.TextMain, TextAlignmentOptions.TopLeft);
            UIKit.PlacePivot(hint.rectTransform, top, top, new Vector2(0, row.anchoredPosition.y - 88), new Vector2(560, lines * 25 + 2));
            for (int i = field + 1; i < form.fields.Length; i++) Lower((RectTransform)form.fields[i].transform.parent);
            Lower(form.message.rectTransform); Lower((RectTransform)form.submit.transform);
            ((RectTransform)form.panel.transform).sizeDelta += new Vector2(0, room);
            void Lower(RectTransform r) => r.anchoredPosition -= new Vector2(0, room);
        }

        Button Link(Form form, string label, float x, float width, Action click)
        {
            var b = UIKit.Button(form.panel.transform, label, () => { if (!working) click(); }, new Vector2(width, 50));
            UIKit.PlacePivot((RectTransform)b.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(x, 30), new Vector2(width, 50));
            return b;
        }

        sealed class Spinner : MonoBehaviour { void Update() => transform.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * -180); }
    }
}
