using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace QuizPersistence
{
    public class SessionManager : MonoBehaviour
    {
        const string PrefToken = "session.token";
        const string PrefLastUser = "session.lastUsername";

        public static SessionManager Instance { get; private set; }

        [Tooltip("URL de la API intermedia (no de MongoDB).")]
        [SerializeField] string apiBaseUrl = "http://localhost:3000";
        [Tooltip("Segundos máximos de espera por petición.")]
        [SerializeField, Min(1)] int requestTimeoutSeconds = 10;

        public ApiClient Api { get; private set; }
        public UserDto User { get; private set; }
        public ProfileDto Profile { get; private set; }
        public bool IsLoggedIn => User != null;
        public bool IsOffline { get; private set; }
        public int PendingCount => LoadPending().items.Count;
        public string LastUsername => PlayerPrefs.GetString(PrefLastUser, "");

        public event Action SessionChanged;
        public event Action ProfileChanged;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Api = new ApiClient(apiBaseUrl, requestTimeoutSeconds);
        }

        public IEnumerator Register(string username, string email, string password, Action<string> onError)
        {
            ApiResult<AuthResponse> r = null;
            yield return Api.Post<RegisterRequest, AuthResponse>("/api/auth/register",
                new RegisterRequest { username = username, email = email, password = password }, x => r = x);
            if (r.Ok) StartSession(r.Data.token, r.Data.user, r.Data.profile);
            else onError?.Invoke(r.Error);
        }

        public IEnumerator Login(string username, string password, Action<string> onError)
        {
            ApiResult<AuthResponse> r = null;
            yield return Api.Post<LoginRequest, AuthResponse>("/api/auth/login",
                new LoginRequest { username = username, password = password }, x => r = x);
            if (r.Ok)
            {
                StartSession(r.Data.token, r.Data.user, r.Data.profile);
                yield return FlushPending();
            }
            else onError?.Invoke(r.Error);
        }
        //Estoy perdido y enloquecido... turu turu tururututu
        public IEnumerator TryResumeSession(Action<bool> done)
        {
            string token = PlayerPrefs.GetString(PrefToken, "");
            if (string.IsNullOrEmpty(token)) { done?.Invoke(false); yield break; }

            Api.Token = token;
            ApiResult<MeResponse> r = null;
            yield return Api.Get<MeResponse>("/api/auth/me", x => r = x);

            if (r.Ok)
            {
                StartSession(token, r.Data.user, r.Data.profile);
                yield return FlushPending();
                done?.Invoke(true);
            }
            else if (r.IsNetworkError && TryLoadCache(out var cachedUser, out var cachedProfile))
            {
                User = cachedUser;
                Profile = cachedProfile;
                IsOffline = true;
                SessionChanged?.Invoke();
                done?.Invoke(true);
            }
            else
            {
                Logout();
                done?.Invoke(false);
            }
        }

        public void Logout()
        {
            PlayerPrefs.DeleteKey(PrefToken);
            PlayerPrefs.Save();
            Api.Token = null;
            User = null;
            Profile = null;
            IsOffline = false;
            SessionChanged?.Invoke();
        }

        void StartSession(string token, UserDto user, ProfileDto profile)
        {
            Api.Token = token;
            User = user;
            IsOffline = false;
            PlayerPrefs.SetString(PrefToken, token);
            PlayerPrefs.SetString(PrefLastUser, user.username);
            PlayerPrefs.Save();
            SetProfile(profile);
            SessionChanged?.Invoke();
        }

        public IEnumerator RefreshProfile(Action<string> onError = null)
        {
            ApiResult<ProfileDto> r = null;
            yield return Api.Get<ProfileDto>("/api/profile", x => r = x);
            if (HandleAuthFailure(r)) yield break;
            if (r.Ok) { IsOffline = false; SetProfile(r.Data); }
            else { IsOffline = r.IsNetworkError; onError?.Invoke(r.Error); }
        }

        public IEnumerator UpdateProfile(string displayName, float volume, string language, Action<string> onError)
        {
            var body = new ProfileUpdateRequest
            {
                displayName = displayName,
                settings = new SettingsDto { volume = volume, language = language }
            };
            ApiResult<ProfileDto> r = null;
            yield return Api.Put<ProfileUpdateRequest, ProfileDto>("/api/profile", body, x => r = x);
            if (HandleAuthFailure(r)) yield break;
            if (r.Ok) SetProfile(r.Data);
            else onError?.Invoke(r.Error);
        }
        public IEnumerator SubmitMatch(int correct, int total, int seconds, Action<string> onInfo)
        {
            var match = new MatchRequest
            {
                clientMatchId = Guid.NewGuid().ToString("N"),
                correctAnswers = correct,
                totalQuestions = total,
                durationSeconds = seconds
            };

            ApiResult<MatchResponse> r = null;
            yield return Api.Post<MatchRequest, MatchResponse>("/api/matches", match, x => r = x);
            if (HandleAuthFailure(r)) yield break;

            if (r.Ok)
            {
                IsOffline = false;
                SetProfile(r.Data.profile);
                onInfo?.Invoke(Localization.T("match.saved", r.Data.match.score));
            }
            else if (r.IsNetworkError)
            {
                IsOffline = true;
                var pending = LoadPending();
                pending.items.Add(match);
                SavePending(pending);
                ProfileChanged?.Invoke();
                onInfo?.Invoke(Localization.T("match.queued"));
            }
            else onInfo?.Invoke(r.Error);
        }

        public IEnumerator FlushPending()
        {
            var pending = LoadPending();
            while (pending.items.Count > 0)
            {
                ApiResult<MatchResponse> r = null;
                yield return Api.Post<MatchRequest, MatchResponse>("/api/matches", pending.items[0], x => r = x);
                if (r.IsNetworkError || r.IsUnauthorized) yield break; // se reintentará más tarde
                // Ok, duplicado o rechazado por validación: en todos los casos sale de la cola.
                if (r.Ok) SetProfile(r.Data.profile);
                pending.items.RemoveAt(0);
                SavePending(pending);
            }
        }

        public IEnumerator GetRecentMatches(int limit, Action<ApiResult<MatchListResponse>> done)
        {
            ApiResult<MatchListResponse> r = null;
            yield return Api.Get<MatchListResponse>($"/api/matches?limit={limit}", x => r = x);
            if (!HandleAuthFailure(r)) done?.Invoke(r);
        }

        public IEnumerator GetLeaderboard(Action<ApiResult<LeaderboardResponse>> done)
        {
            ApiResult<LeaderboardResponse> r = null;
            yield return Api.Get<LeaderboardResponse>("/api/leaderboard", x => r = x);
            if (!HandleAuthFailure(r)) done?.Invoke(r);
        }

        bool HandleAuthFailure<T>(ApiResult<T> r)
        {
            if (!r.IsUnauthorized) return false;
            Debug.Log("[Session] Token rechazado: se cierra la sesión");
            Logout();
            return true;
        }

        void SetProfile(ProfileDto profile)
        {
            Profile = profile;
            SaveCache();
            AudioListener.volume = profile.settings.volume;
            ProfileChanged?.Invoke();
        }

        //Caché en disco

        [Serializable] class CacheFile { public UserDto user; public ProfileDto profile; }

        string UserFile(string kind) =>
            Path.Combine(Application.persistentDataPath, $"{kind}_{(User != null ? User.id : "anon")}.json");

        string CacheIndexFile => Path.Combine(Application.persistentDataPath, "last_session.json");

        void SaveCache()
        {
            if (User == null) return;
            var json = JsonUtility.ToJson(new CacheFile { user = User, profile = Profile }, true);
            WriteAtomic(CacheIndexFile, json);
        }

        bool TryLoadCache(out UserDto user, out ProfileDto profile)
        {
            user = null; profile = null;
            try
            {
                if (!File.Exists(CacheIndexFile)) return false;
                var c = JsonUtility.FromJson<CacheFile>(File.ReadAllText(CacheIndexFile));
                if (c?.user == null || c.user.username != LastUsername) return false;
                user = c.user; profile = c.profile;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Session] Caché corrupta, se ignora: " + e.Message);
                return false;
            }
        }

        PendingMatches LoadPending()
        {
            try
            {
                string f = UserFile("pending");
                return File.Exists(f) ? JsonUtility.FromJson<PendingMatches>(File.ReadAllText(f)) ?? new PendingMatches()
                                      : new PendingMatches();
            }
            catch { return new PendingMatches(); }
        }

        void SavePending(PendingMatches p) => WriteAtomic(UserFile("pending"), JsonUtility.ToJson(p, true));

        /// <summary>Escribe en un .tmp y lo renombra: si el juego se cierra a mitad, no queda un JSON a medias.</summary>
        static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
