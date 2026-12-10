using System;
using System.Collections;
using UnityEditor;
using UnityEngine;

namespace QuizPersistence.EditorTools
{
    public static class ApiSmokeTest
    {
        public static void Run()
        {
            int failures = 0;
            void Check(bool cond, string what)
            {
                Debug.Log((cond ? "[SMOKE] OK   " : "[SMOKE] FAIL ") + what);
                if (!cond) failures++;
            }

            var api = new ApiClient("http://localhost:3000");
            string user = "smoke_" + DateTime.Now.ToString("HHmmss");

            ApiResult<AuthResponse> reg = null;
            Drive(api.Post<RegisterRequest, AuthResponse>("/api/auth/register",
                new RegisterRequest { username = user, email = user + "@test.com", password = "clave1234" }, r => reg = r));
            Check(reg.Ok && !string.IsNullOrEmpty(reg.Data.token), $"registro de {user} ({reg.Status})");
            Check(reg.Ok && reg.Data.profile.level == 1 && reg.Data.profile.settings.language == "es", "perfil inicial deserializado");

            ApiResult<AuthResponse> bad = null;
            Drive(api.Post<LoginRequest, AuthResponse>("/api/auth/login",
                new LoginRequest { username = user, password = "incorrecta1" }, r => bad = r));
            Check(!bad.Ok && bad.Status == 401 && bad.Error == "Usuario o contraseña incorrectos", "login erróneo -> 401 con mensaje legible");

            ApiResult<AuthResponse> login = null;
            Drive(api.Post<LoginRequest, AuthResponse>("/api/auth/login",
                new LoginRequest { username = user.ToUpper(), password = "clave1234" }, r => login = r));
            Check(login.Ok, "login correcto (usuario sin distinguir mayúsculas)");
            api.Token = login.Data.token;

            ApiResult<ProfileDto> upd = null;
            Drive(api.Put<ProfileUpdateRequest, ProfileDto>("/api/profile", new ProfileUpdateRequest
            {
                displayName = "Smokey",
                settings = new SettingsDto { volume = 0.25f, language = "en" }
            }, r => upd = r));
            Check(upd.Ok && upd.Data.displayName == "Smokey" && Mathf.Approximately(upd.Data.settings.volume, 0.25f), "actualizar perfil");

            ApiResult<MatchResponse> m = null;
            var match = new MatchRequest { clientMatchId = Guid.NewGuid().ToString("N"), correctAnswers = 7, totalQuestions = 10, durationSeconds = 90 };
            Drive(api.Post<MatchRequest, MatchResponse>("/api/matches", match, r => m = r));
            Check(m.Ok && m.Data.match.score == 700 && m.Data.profile.gamesPlayed == 1, "subir partida");

            ApiResult<MatchResponse> dup = null;
            Drive(api.Post<MatchRequest, MatchResponse>("/api/matches", match, r => dup = r));
            Check(dup.Ok && dup.Data.duplicated && dup.Data.profile.gamesPlayed == 1, "reintento idempotente (cola offline)");

            ApiResult<MeResponse> me = null;
            Drive(api.Get<MeResponse>("/api/auth/me", r => me = r));
            Check(me.Ok && me.Data.user.username == user && me.Data.profile.displayName == "Smokey", "auto-login con token (/me)");

            ApiResult<MatchListResponse> list = null;
            Drive(api.Get<MatchListResponse>("/api/matches?limit=5", r => list = r));
            Check(list.Ok && list.Data.matches.Count == 1, "historial de partidas (lista envuelta)");

            ApiResult<LeaderboardResponse> board = null;
            Drive(api.Get<LeaderboardResponse>("/api/leaderboard", r => board = r));
            Check(board.Ok && board.Data.entries.Count >= 1, "ranking");

            api.Token = "token.invalido";
            ApiResult<ProfileDto> unauth = null;
            Drive(api.Get<ProfileDto>("/api/profile", r => unauth = r));
            Check(unauth.IsUnauthorized, "token inválido -> 401");

            var offline = new ApiClient("http://localhost:3999", 3);
            ApiResult<MeResponse> off = null;
            Drive(offline.Get<MeResponse>("/api/auth/me", r => off = r));
            Check(off.IsNetworkError, "servidor caído -> error de red detectado (Status 0)");

            Debug.Log(failures == 0 ? "[SMOKE] TODAS LAS PRUEBAS OK" : $"[SMOKE] {failures} FALLO(S)");
            if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        //Ejecuta una corrutina de forma sincrona en el editor espera a las peticiones web
        static void Drive(IEnumerator routine)
        {
            var deadline = DateTime.Now.AddSeconds(30);
            while (routine.MoveNext())
            {
                if (routine.Current is AsyncOperation op)
                    while (!op.isDone && DateTime.Now < deadline) System.Threading.Thread.Sleep(10);
                if (routine.Current is IEnumerator nested) Drive(nested);
            }
        }
    }
}
