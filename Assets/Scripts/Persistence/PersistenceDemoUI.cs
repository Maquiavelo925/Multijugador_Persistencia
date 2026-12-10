using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using static QuizPersistence.Localization;

namespace QuizPersistence
{
    public class PersistenceDemoUI : MonoBehaviour
    {
        static readonly Regex UsernameRe = new Regex("^[a-zA-Z0-9_]{3,20}$");
        static readonly Regex EmailRe = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$");

        [SerializeField] SessionManager session;

        [Header("Pantalla de acceso")]
        [SerializeField] GameObject authPanel;
        [SerializeField] Text authTitle;
        [SerializeField] InputField usernameInput;
        [SerializeField] InputField emailInput;
        [SerializeField] InputField passwordInput;
        [SerializeField] Text submitLabel;
        [SerializeField] Text toggleModeLabel;
        [SerializeField] Text authMessage;

        [Header("Pantalla de perfil")]
        [SerializeField] GameObject profilePanel;
        [SerializeField] Text welcomeText;
        [SerializeField] Text statusText;
        [SerializeField] Text statsText;
        [SerializeField] InputField displayNameInput;
        [SerializeField] Slider volumeSlider;
        [SerializeField] Dropdown languageDropdown;
        [SerializeField] Text historyText;
        [SerializeField] Text profileMessage;

        [Header("Partida simulada")]
        [SerializeField, Min(1)] int questionsPerMatch = 10;
        [SerializeField] Vector2Int secondsRange = new Vector2Int(40, 240);

        bool _registerMode;
        bool _busy;

        IEnumerator Start()
        {
            if (session == null) session = SessionManager.Instance;
            session.SessionChanged += OnSessionChanged;
            session.ProfileChanged += RefreshProfileView;
            LanguageChanged += OnLanguageApplied;

            languageDropdown.SetValueWithoutNotify(Language == "en" ? 1 : 0);
            ApplyMode();
            ShowAuth();
            authMessage.text = T("checking");
            yield return session.TryResumeSession(resumed =>
            {
                if (!resumed && authMessage.text == T("checking")) authMessage.text = "";
            });
        }

        void OnDestroy()
        {
            LanguageChanged -= OnLanguageApplied;
            if (session == null) return;
            session.SessionChanged -= OnSessionChanged;
            session.ProfileChanged -= RefreshProfileView;
        }

        void Update()
        {
            if (authPanel.activeSelf && !_busy &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                OnSubmit();
        }

        void OnSessionChanged()
        {
            if (session.IsLoggedIn)
            {
                SetLanguage(session.Profile.settings.language); // al iniciar sesión manda el idioma guardado en la nube
                ShowProfile();
                StartCoroutine(LoadHistory());
            }
            else ShowAuth();
        }

        // ============================================================ EVENTOS DE LA UI

        public void OnSubmit()
        {
            if (_busy) return;
            string user = usernameInput.text.Trim();
            string pass = passwordInput.text;

            // Validación en cliente para dar respuesta inmediata. El servidor vuelve a validar todo.
            if (!UsernameRe.IsMatch(user)) { authMessage.text = T("err.username"); return; }
            if (_registerMode)
            {
                if (!EmailRe.IsMatch(emailInput.text.Trim())) { authMessage.text = T("err.email"); return; }
                if (pass.Length < 8 || !Regex.IsMatch(pass, "[A-Za-z]") || !Regex.IsMatch(pass, "[0-9]"))
                { authMessage.text = T("err.password"); return; }
            }
            else if (pass.Length == 0) { authMessage.text = T("err.noPassword"); return; }

            StartCoroutine(Busy(_registerMode
                ? session.Register(user, emailInput.text.Trim(), pass, ShowAuthError)
                : session.Login(user, pass, ShowAuthError), authMessage));
        }

        public void ToggleMode()
        {
            _registerMode = !_registerMode;
            ApplyMode();
            authMessage.text = "";
        }

        public void OnPlayMatch()
        {
            if (_busy) return;
            // Simula el resultado de una ronda del quiz (aquí se conectaría el Quiz Network real).
            int total = questionsPerMatch;
            int correct = Random.Range(0, total + 1);
            int seconds = Random.Range(secondsRange.x, secondsRange.y + 1);
            StartCoroutine(Busy(session.SubmitMatch(correct, total, seconds, msg =>
            {
                profileMessage.text = T("match.result", correct, total, seconds, msg);
                StartCoroutine(LoadHistory());
            }), profileMessage));
        }

        public void OnSaveProfile()
        {
            if (_busy || !session.IsLoggedIn) return;
            StartCoroutine(Busy(session.UpdateProfile(displayNameInput.text.Trim(), volumeSlider.value, SelectedLanguage(),
                err => profileMessage.text = err), profileMessage, T("prefs.saved")));
        }

        /// <summary>Desplegable de idioma (OnValueChanged): cambia el idioma al momento y, con sesión, lo guarda en la nube.</summary>
        public void OnLanguageChanged(int index)
        {
            SetLanguage(index == 1 ? "en" : "es");
            if (session.IsLoggedIn) OnSaveProfile();
        }

        public void OnLogout() => session.Logout();

        // ============================================================ LÓGICA DE VISTA

        string SelectedLanguage() => languageDropdown.value == 1 ? "en" : "es";

        void OnLanguageApplied()
        {
            languageDropdown.SetValueWithoutNotify(Language == "en" ? 1 : 0);
            ApplyMode();
            RefreshProfileView();
            if (session.IsLoggedIn) StartCoroutine(LoadHistory());
        }

        void ApplyMode()
        {
            emailInput.gameObject.SetActive(_registerMode);
            authTitle.text = T(_registerMode ? "register.title" : "login.title");
            submitLabel.text = T(_registerMode ? "register.button" : "login.button");
            toggleModeLabel.text = T(_registerMode ? "toggle.toLogin" : "toggle.toRegister");
        }

        void ShowAuthError(string error)
        {
            authMessage.text = error;
            passwordInput.text = "";
        }

        IEnumerator Busy(IEnumerator op, Text label, string successMessage = null)
        {
            _busy = true;
            SetInteractable(false);
            string connecting = T("connecting");
            label.text = connecting;
            yield return op;
            if (label.text == connecting) label.text = successMessage ?? "";
            SetInteractable(true);
            _busy = false;
        }

        IEnumerator LoadHistory()
        {
            yield return session.GetRecentMatches(5, r =>
            {
                if (!r.Ok) { historyText.text = r.IsNetworkError ? T("history.offline") : r.Error; return; }
                var sb = new StringBuilder(T("history.title")).Append('\n');
                if (r.Data.matches.Count == 0) sb.Append(T("history.empty")).Append('\n');
                foreach (var m in r.Data.matches)
                    sb.AppendLine($"{Short(m.playedAt)}  ·  {m.correctAnswers}/{m.totalQuestions}  ·  {m.score} pts");
                historyText.text = sb.ToString();
            });
            yield return session.GetLeaderboard(r =>
            {
                if (!r.Ok) return;
                var sb = new StringBuilder("\n").Append(T("top.title")).Append('\n');
                for (int i = 0; i < r.Data.entries.Count; i++)
                    sb.AppendLine($"{i + 1}. {r.Data.entries[i].displayName} — {r.Data.entries[i].bestScore} ({T("level.short")} {r.Data.entries[i].level})");
                historyText.text += sb.ToString();
            });
        }

        void ShowAuth()
        {
            authPanel.SetActive(true);
            profilePanel.SetActive(false);
            usernameInput.text = session.LastUsername;
            passwordInput.text = "";
        }

        void ShowProfile()
        {
            authPanel.SetActive(false);
            profilePanel.SetActive(true);
            profileMessage.text = "";
            historyText.text = "";
            RefreshProfileView();
        }

        void RefreshProfileView()
        {
            var p = session.Profile;
            var u = session.User;
            if (p == null || u == null) return;

            welcomeText.text = T("hello", p.displayName);
            statsText.text = T("stats", u.username, u.email, p.level, p.xp, p.gamesPlayed,
                               p.bestScore, p.totalScore, Short(u.createdAt), Short(u.lastLoginAt));
            displayNameInput.text = p.displayName;
            volumeSlider.SetValueWithoutNotify(p.settings.volume);
            languageDropdown.SetValueWithoutNotify(Language == "en" ? 1 : 0);

            int pending = session.PendingCount;
            statusText.text = session.IsOffline
                ? $"<color=#ffb347>{T("status.offline")}{(pending > 0 ? T("status.pending", pending) : "")}</color>"
                : $"<color=#7CFC9A>{T("status.online")}</color>";
        }

        static string Short(string iso) =>
            string.IsNullOrEmpty(iso) || iso.Length < 16 ? iso : iso.Substring(0, 16).Replace('T', ' ');

        void SetInteractable(bool value)
        {
            foreach (var s in authPanel.GetComponentsInChildren<Selectable>(true)) s.interactable = value;
            foreach (var s in profilePanel.GetComponentsInChildren<Selectable>(true)) s.interactable = value;
        }
    }
}
