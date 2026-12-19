using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// The three Cloud Firestore operations the game needs. Every request carries the player's ID token, so
    /// firestore.rules decide what is allowed.
    /// </summary>
    public sealed class FirestoreClient
    {
        readonly FirebaseConfig config;
        readonly AuthenticationManager auth;

        public FirestoreClient(FirebaseConfig config, AuthenticationManager auth) { this.config = config; this.auth = auth; }

        /// <summary>Loads players/{uid} of the signed-in player. NotFound means the profile was never created.</summary>
        public async Task<(OnlineResult result, PlayerDocument document)> LoadPlayer()
        {
            var (result, body) = await Authorized(token => OnlineHttp.Get(config.FirestoreUrl + "/players/" + Uri.EscapeDataString(auth.Uid), token));
            return (result, result.Ok ? PlayerDocument.FromBody(body) : null);
        }

        /// <summary>The owner of a username, or null when it is free.</summary>
        public async Task<(OnlineResult result, string owner)> UsernameOwner(string username)
        {
            var reply = await OnlineHttp.Get(config.FirestoreUrl + "/usernames/" + Uri.EscapeDataString(AccountRules.Key(username)));
            if (reply.Status == 404) return (OnlineResult.Success, null);
            var result = Explain(reply);
            return (result, result.Ok ? Json.Str(reply.Body, "fields", "uid", "stringValue") : null);
        }

        /// <summary>
        /// Creates the profile and reserves the username in one atomic commit. Both documents must not exist yet, so when two
        /// players ask for the same name at the same moment Firestore accepts exactly one of them.
        /// </summary>
        public async Task<OnlineResult> CreatePlayer(string username, SaveData fresh, PlayerDocument.PlayerSettings settings, string device)
        {
            username = username.Trim();
            string key = AccountRules.Key(username), uid = auth.Uid;
            var fields = PlayerDocument.ToFields(fresh, settings, device);
            fields["username"] = PlayerDocument.Str(username);
            fields["usernameKey"] = PlayerDocument.Str(key);
            var mustBeNew = Json.Obj("exists", false);
            var writes = new List<object>
            {
                Json.Obj("update", Json.Obj("name", config.DatabasePath + "/players/" + uid, "fields", fields), "updateTransforms", ServerTime("createdAt", "lastSaved"), "currentDocument", mustBeNew),
                Json.Obj("update", Json.Obj("name", config.DatabasePath + "/usernames/" + key, "fields", Json.Obj("uid", PlayerDocument.Str(uid))), "updateTransforms", ServerTime("createdAt"), "currentDocument", mustBeNew),
            };
            var (result, _) = await Commit(writes);
            return result;
        }

        /// <summary>Uploads progress if the cloud copy is still the version this device knows. Returns the new version.</summary>
        public async Task<(OnlineResult result, string version)> SavePlayer(SaveData save, PlayerDocument.PlayerSettings settings, string device)
        {
            var write = Json.Obj(
                "update", Json.Obj("name", config.DatabasePath + "/players/" + auth.Uid, "fields", PlayerDocument.ToFields(save, settings, device)),
                "updateMask", Json.Obj("fieldPaths", PlayerDocument.FieldMask),
                "updateTransforms", ServerTime("lastSaved"),
                "currentDocument", Json.Obj("updateTime", save.cloudVersion));
            var (result, body) = await Commit(new List<object> { write });
            string version = null;
            if (result.Ok && Json.Get(body, "writeResults") is List<object> results && results.Count > 0) version = Json.Str(results[0], "updateTime");
            return (result, version);
        }

        Task<(OnlineResult, object)> Commit(List<object> writes) => Authorized(token => OnlineHttp.Post(config.FirestoreUrl + ":commit", Json.Obj("writes", writes), token));

        static List<object> ServerTime(params string[] fields)
        {
            var l = new List<object>(); foreach (var f in fields) l.Add(Json.Obj("fieldPath", f, "setToServerValue", "REQUEST_TIME"));
            return l;
        }

        /// <summary>Sends a request with a valid token; an expired one is renewed once.</summary>
        async Task<(OnlineResult, object)> Authorized(Func<string, Task<HttpReply>> send)
        {
            var token = await auth.EnsureToken();
            if (!token.Ok) return (token, null);
            var reply = await send(auth.Token);
            if (reply.Status == 401)
            {
                token = await auth.EnsureToken(true);
                if (!token.Ok) return (token, null);
                reply = await send(auth.Token);
            }
            return (Explain(reply), reply.Body);
        }

        static OnlineResult Explain(HttpReply reply)
        {
            if (reply.Ok) return OnlineResult.Success;
            if (reply.Status == 0) return new OnlineResult(OnlineFailure.Network, "The kingdom's archives cannot be reached. Check your internet connection and try again.");
            if (reply.Status == 401) return new OnlineResult(OnlineFailure.SessionExpired, "Your session has ended. Please log in again.");
            if (reply.ErrorStatus == "FAILED_PRECONDITION" || reply.ErrorStatus == "ABORTED" || reply.Status == 409) return new OnlineResult(OnlineFailure.Conflict, "Progress was changed on another device.");
            if (reply.Status == 429 || reply.Status >= 500) return new OnlineResult(OnlineFailure.Busy, "The server is busy. Please try again in a moment.");
            if (reply.Status == 404) return new OnlineResult(OnlineFailure.NotFound, "Nothing was found.");
            Debug.LogWarning("Lost Kingdom online: Firestore answered " + reply.Status + " " + reply.ErrorStatus + " " + reply.Error);
            return new OnlineResult(OnlineFailure.Rejected, "The server refused the request.");
        }
    }
}
