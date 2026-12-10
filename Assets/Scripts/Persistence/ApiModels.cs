using System;
using System.Collections.Generic;

namespace QuizPersistence
{
    [Serializable] public class RegisterRequest { public string username; public string email; public string password; }
    [Serializable] public class LoginRequest { public string username; public string password; }

    [Serializable]
    public class UserDto
    {
        public string id;
        public string username;
        public string email;
        public string createdAt;
        public string lastLoginAt;
    }

    [Serializable] public class SettingsDto { public float volume = 0.8f; public string language = "es"; }

    [Serializable]
    public class ProfileDto
    {
        public string displayName;
        public int level;
        public int xp;
        public int totalScore;
        public int bestScore;
        public int gamesPlayed;
        public SettingsDto settings = new SettingsDto();
        public string updatedAt;
    }

    [Serializable] public class AuthResponse { public string token; public UserDto user; public ProfileDto profile; }
    [Serializable] public class MeResponse { public UserDto user; public ProfileDto profile; }

    [Serializable] public class ProfileUpdateRequest { public string displayName; public SettingsDto settings; }

    [Serializable]
    public class MatchRequest
    {
        public string clientMatchId;
        public int correctAnswers;
        public int totalQuestions;
        public int durationSeconds;
    }

    [Serializable]
    public class MatchDto
    {
        public string clientMatchId;
        public int score;
        public int correctAnswers;
        public int totalQuestions;
        public int durationSeconds;
        public string playedAt;
    }

    [Serializable] public class MatchResponse { public bool duplicated; public MatchDto match; public ProfileDto profile; }
    [Serializable] public class MatchListResponse { public List<MatchDto> matches = new List<MatchDto>(); }

    [Serializable] public class LeaderboardEntry { public string displayName; public int bestScore; public int level; }
    [Serializable] public class LeaderboardResponse { public List<LeaderboardEntry> entries = new List<LeaderboardEntry>(); }

    [Serializable] public class ErrorResponse { public string error; }

    /// <summary>Cola local de partidas que no se pudieron subir (sin conexión).</summary>
    [Serializable] public class PendingMatches { public List<MatchRequest> items = new List<MatchRequest>(); }

    /// <summary>Resultado de una llamada: o Data, o un error legible para mostrar al jugador.</summary>
    public class ApiResult<T>
    {
        public bool Ok;
        public long Status;          // 0 = no hubo respuesta (sin red / timeout)
        public T Data;
        public string Error;

        public bool IsNetworkError => Status == 0;
        public bool IsUnauthorized => Status == 401;
    }
}
