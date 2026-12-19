using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Keeps the sign-in token between launches. Passwords are never stored. On Windows the token is encrypted for the
    /// current Windows user (DPAPI). Other platforms rely on the app's or browser's private storage.
    /// </summary>
    public static class SecureStore
    {
        public static void Set(string key, string value)
        {
            string stored = Protect(value);
            if (stored == null) { Delete(key); return; } // Better to ask for a new login than to store it unprotected.
            PlayerPrefs.SetString(key, stored); PlayerPrefs.Save();
        }

        public static string Get(string key)
        {
            string stored = PlayerPrefs.GetString(key, "");
            return stored.Length == 0 ? null : Unprotect(stored);
        }

        public static void Delete(string key) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr data; }

        const int NoUI = 1;
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(ref Blob input, string description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

        static string Protect(string value) { var b = Transform(Encoding.UTF8.GetBytes(value), true); return b == null ? null : Convert.ToBase64String(b); }

        static string Unprotect(string stored)
        {
            byte[] raw;
            try { raw = Convert.FromBase64String(stored); } catch (FormatException) { return null; }
            var b = Transform(raw, false);
            return b == null ? null : Encoding.UTF8.GetString(b);
        }

        static byte[] Transform(byte[] bytes, bool protect)
        {
            var input = new Blob { size = bytes.Length, data = Marshal.AllocHGlobal(Mathf.Max(1, bytes.Length)) };
            var output = new Blob();
            try
            {
                Marshal.Copy(bytes, 0, input.data, bytes.Length);
                bool ok = protect ? CryptProtectData(ref input, "Lost Kingdom", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUI, ref output)
                                  : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUI, ref output);
                if (!ok) return null;
                var result = new byte[output.size];
                Marshal.Copy(output.data, result, 0, output.size);
                return result;
            }
            finally { Marshal.FreeHGlobal(input.data); if (output.data != IntPtr.Zero) LocalFree(output.data); }
        }
#else
        static string Protect(string value) => value;
        static string Unprotect(string stored) => stored;
#endif
    }
}
