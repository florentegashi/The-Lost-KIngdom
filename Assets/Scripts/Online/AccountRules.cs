using System.Text.RegularExpressions;

namespace LostKingdom.Online
{
    /// <summary>Checks shared by the registration and login screens. Each returns null when the value is fine, or a message.</summary>
    public static class AccountRules
    {
        public const int MinPassword = 8;
        /// <summary>Shown on the registration screen. Keep it the same as the password policy in the Firebase console.</summary>
        public const string PasswordHint = "At least 8 characters, with a capital letter, a number and a special character (such as ! ? @ #).";
        public const string EmailHint = "Your email is used only for your game account.";
        // The characters that Firebase counts as special. Others, such as + or =, are allowed but do not count.
        const string Special = "^$*.[]{}()?\"!@#%&/\\,><':;|_~";
        // The same username pattern is enforced by firestore.rules.
        static readonly Regex UsernamePattern = new Regex("^[A-Za-z][A-Za-z0-9_]{2,19}$", RegexOptions.CultureInvariant);
        static readonly Regex EmailPattern = new Regex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", RegexOptions.CultureInvariant);

        /// <summary>Usernames are unique regardless of upper and lower case.</summary>
        public static string Key(string username) => username.Trim().ToLowerInvariant();

        public static string Username(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Choose a username.";
            return UsernamePattern.IsMatch(value.Trim()) ? null : "Usernames have 3 to 20 letters, numbers or underscores, and start with a letter.";
        }

        public static string Email(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Enter your email address.";
            return value.Trim().Length <= 254 && EmailPattern.IsMatch(value.Trim()) ? null : "That email address does not look right.";
        }

        public static string NewPassword(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Choose a password.";
            bool capital = false, digit = false, special = false;
            foreach (char c in value) { capital |= c >= 'A' && c <= 'Z'; digit |= c >= '0' && c <= '9'; special |= Special.IndexOf(c) >= 0; }
            var missing = new System.Collections.Generic.List<string>();
            if (value.Length < MinPassword) missing.Add("at least " + MinPassword + " characters");
            if (!capital) missing.Add("a capital letter (A-Z)");
            if (!digit) missing.Add("a number");
            if (!special) missing.Add("a special character (such as ! ? @ #)");
            return missing.Count == 0 ? null : "Your password still needs: " + string.Join(", ", missing) + ".";
        }
    }
}
