using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Firebase Authentication over its official HTTPS API: registration, login, password reset, token refresh and logout.
    /// The Player ID is the UID that Firebase returns; it is never chosen or typed by the client.
    /// </summary>
    public sealed class AuthenticationManager
    {
        const string RefreshKey = "LostKingdom.Online.Session", UidKey = "LostKingdom.Online.Uid", EmailKey = "LostKingdom.Online.Email";
        const string Unreachable = "The kingdom's archives cannot be reached. Check your internet connection and try again.";

        readonly FirebaseConfig config;
        string idToken, refreshToken;
        double expiresAt;
        Task<OnlineResult> refreshing;

        public string Uid { get; private set; }
        public string Email { get; private set; }
        public bool SignedIn => !string.IsNullOrEmpty(Uid);

        public AuthenticationManager(FirebaseConfig config) { this.config = config; }

        /// <summary>Reads the stored session. The token is verified by Firebase on the first request.</summary>
        public bool RestoreStored()
        {
            string token = SecureStore.Get(RefreshKey), uid = SecureStore.Get(UidKey);
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(uid)) return false;
            refreshToken = token; Uid = uid; Email = SecureStore.Get(EmailKey) ?? ""; idToken = null; expiresAt = 0;
            return true;
        }

        public async Task<OnlineResult> Register(string email, string password)
        {
            var reply = await OnlineHttp.Post(config.AuthUrl("signUp"), Json.Obj("email", email.Trim(), "password", password, "returnSecureToken", true));
            return reply.Ok ? Accept(reply.Body) : Explain(reply);
        }

        /// <summary>
        /// Login uses the email address. Finding the email that belongs to a username would expose players' addresses when done
        /// in the client; it needs a trusted server function.
        /// </summary>
        public async Task<OnlineResult> Login(string email, string password)
        {
            var reply = await OnlineHttp.Post(config.AuthUrl("signInWithPassword"), Json.Obj("email", email.Trim(), "password", password, "returnSecureToken", true));
            // Only when the Firebase password policy also forces existing players to upgrade.
            if (!reply.Ok && reply.Error.StartsWith("PASSWORD_DOES_NOT_MEET_REQUIREMENTS"))
                return new OnlineResult(OnlineFailure.Invalid, "Your password no longer meets the rules. Use Forgot password to choose a new one.");
            return reply.Ok ? Accept(reply.Body) : Explain(reply);
        }

        public async Task<OnlineResult> SendPasswordReset(string email)
        {
            var reply = await OnlineHttp.Post(config.AuthUrl("sendOobCode"), Json.Obj("requestType", "PASSWORD_RESET", "email", email.Trim()));
            // Do not reveal whether an address has an account.
            if (reply.Ok || reply.Error.StartsWith("EMAIL_NOT_FOUND")) return OnlineResult.Success;
            return Explain(reply);
        }

        /// <summary>Removes an account that was created moments ago but could not reserve its username.</summary>
        public async Task<bool> DeleteNewAccount()
        {
            if (idToken == null) return false;
            var reply = await OnlineHttp.Post(config.AuthUrl("delete"), Json.Obj("idToken", idToken));
            if (reply.Ok) Logout();
            return reply.Ok;
        }

        public void Logout()
        {
            SecureStore.Delete(RefreshKey); SecureStore.Delete(UidKey); SecureStore.Delete(EmailKey);
            idToken = refreshToken = Uid = Email = null; expiresAt = 0; refreshing = null;
        }

        /// <summary>Makes sure a valid ID token exists. Tokens last an hour and are renewed five minutes early.</summary>
        public async Task<OnlineResult> EnsureToken(bool force = false)
        {
            if (string.IsNullOrEmpty(refreshToken)) return Expired;
            if (!force && idToken != null && Time.realtimeSinceStartupAsDouble < expiresAt - 300) return OnlineResult.Success;
            if (refreshing == null || refreshing.IsCompleted) refreshing = Refresh();
            return await refreshing;
        }

        public string Token => idToken;

        async Task<OnlineResult> Refresh()
        {
            string used = refreshToken;
            var reply = await OnlineHttp.PostForm(config.TokenUrl, "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(used));
            if (used != refreshToken) return Expired; // Logged out, or another account signed in, while waiting.
            if (!reply.Ok)
            {
                if (reply.Status == 400 || reply.Status == 401 || reply.Status == 403)
                {
                    string e = reply.Error;
                    if (e.StartsWith("TOKEN_EXPIRED") || e.StartsWith("USER_DISABLED") || e.StartsWith("USER_NOT_FOUND") || e.StartsWith("INVALID_REFRESH_TOKEN") || e.StartsWith("INVALID_GRANT")) return Expired;
                }
                return Explain(reply);
            }
            if (Json.Str(reply.Body, "user_id") != Uid) return Expired;
            idToken = Json.Str(reply.Body, "id_token");
            refreshToken = Json.Str(reply.Body, "refresh_token") ?? refreshToken;
            SetExpiry(Json.Str(reply.Body, "expires_in"));
            SecureStore.Set(RefreshKey, refreshToken);
            return idToken != null ? OnlineResult.Success : Expired;
        }

        OnlineResult Accept(object body)
        {
            string uid = Json.Str(body, "localId"), id = Json.Str(body, "idToken"), refresh = Json.Str(body, "refreshToken");
            if (uid == null || id == null || refresh == null) return new OnlineResult(OnlineFailure.Busy, "The server sent an unexpected answer. Please try again.");
            Uid = uid; Email = Json.Str(body, "email") ?? ""; idToken = id; refreshToken = refresh; refreshing = null;
            SetExpiry(Json.Str(body, "expiresIn"));
            SecureStore.Set(RefreshKey, refresh); SecureStore.Set(UidKey, uid); SecureStore.Set(EmailKey, Email);
            return OnlineResult.Success;
        }

        void SetExpiry(string seconds)
        {
            if (!double.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out double s)) s = 3600;
            expiresAt = Time.realtimeSinceStartupAsDouble + s;
        }

        static readonly OnlineResult Expired = new OnlineResult(OnlineFailure.SessionExpired, "Your session has ended. Please log in again.");
        static readonly OnlineResult WrongCredentials = new OnlineResult(OnlineFailure.Invalid, "The login details are not correct, or this account does not exist.");

        static OnlineResult Explain(HttpReply reply)
        {
            if (reply.Status == 0) return new OnlineResult(OnlineFailure.Network, Unreachable);
            string code = reply.Error; // For example "WEAK_PASSWORD : Password should be at least 6 characters"
            int cut = code.IndexOf(' '); if (cut > 0) code = code.Substring(0, cut);
            switch (code)
            {
                case "EMAIL_EXISTS": return new OnlineResult(OnlineFailure.Invalid, "An account with this email already exists. Try logging in.");
                case "INVALID_EMAIL": case "MISSING_EMAIL": return new OnlineResult(OnlineFailure.Invalid, "That email address does not look right.");
                case "WEAK_PASSWORD": case "PASSWORD_DOES_NOT_MEET_REQUIREMENTS": case "MISSING_PASSWORD": return new OnlineResult(OnlineFailure.Invalid, "Choose a stronger password. " + AccountRules.PasswordHint);
                // Firebase deliberately does not say which of the two is wrong when email enumeration protection is on.
                case "INVALID_LOGIN_CREDENTIALS": case "INVALID_PASSWORD": case "EMAIL_NOT_FOUND": return WrongCredentials;
                case "USER_DISABLED": return new OnlineResult(OnlineFailure.Invalid, "This account has been disabled.");
                case "TOO_MANY_ATTEMPTS_TRY_LATER": case "QUOTA_EXCEEDED": return new OnlineResult(OnlineFailure.Busy, "Too many attempts. Please wait a few minutes and try again.");
                case "OPERATION_NOT_ALLOWED": case "CONFIGURATION_NOT_FOUND":
                    Debug.LogError("Lost Kingdom online: Email/Password sign-in is not enabled in the Firebase console.");
                    return new OnlineResult(OnlineFailure.Rejected, "Accounts are not available right now.");
            }
            if (reply.Status >= 500 || reply.Status == 429) return new OnlineResult(OnlineFailure.Busy, "The server is busy. Please try again in a moment.");
            Debug.LogWarning("Lost Kingdom online: Firebase Authentication answered " + reply.Status + " " + reply.Error);
            return new OnlineResult(OnlineFailure.Rejected, "Accounts are not available right now. Please try again later.");
        }
    }
}
