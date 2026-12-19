using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// Accounts: name + email + password. Firebase (FirebaseService.cs) is the real store; this keeps a copy on
// the device so login also works offline / without Firebase set up.
// Passwords are never stored as typed: only a salted PBKDF2 hash (HashPassword below).
public static class AccountManager
{
    [Serializable] public class Account { public string name; public string email; public string salt; public string hash; public string phone; }
    [Serializable] class AccountList { public List<Account> accounts = new List<Account>(); }

    // v2 = accounts with passwords. Changing the key wipes the old (email-only) accounts on every device.
    const string KEY = "nyp_oh_accounts_v2";
    const string CURRENT = "nyp_oh_current_email_v2";
    public const int MinPasswordLength = 6;

    public static Account Current { get; private set; }
    public static bool IsGuest { get; private set; }
    public static bool LoggedIn => Current != null;
    public static string DisplayName => LoggedIn ? Current.name : "Guest";

    static AccountList Load()
    {
        var json = PlayerPrefs.GetString(KEY, "");
        return string.IsNullOrEmpty(json) ? new AccountList() : JsonUtility.FromJson<AccountList>(json);
    }

    static void Save(AccountList list)
    {
        PlayerPrefs.SetString(KEY, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    public static bool ValidEmail(string email) =>
        !string.IsNullOrWhiteSpace(email) && Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    // phone: 8 to 15 digits, may start with + (e.g. 9123 4567 or +65 9123 4567). Returns digits only (+ kept), or null if invalid.
    public static string CleanPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        string p = phone.Trim();
        bool plus = p.StartsWith("+");
        string digits = Regex.Replace(p, @"[^0-9]", "");
        if (digits.Length < 8 || digits.Length > 15) return null;
        return (plus ? "+" : "") + digits;
    }

    // null if OK, otherwise the message to show
    public static string CheckPassword(string password) =>
        string.IsNullOrEmpty(password) ? "Please enter a password."
        : password.Length < MinPasswordLength ? "Password needs at least " + MinPasswordLength + " characters." : null;

    // ---------------- password hashing (PBKDF2-SHA1, 10k rounds, random 16-byte salt) ----------------
    public static string NewSalt()
    {
        var b = new byte[16];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
        return Convert.ToBase64String(b);
    }

    public static string HashPassword(string password, string salt)
    {
        using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password ?? ""), Convert.FromBase64String(salt), 10000))
            return Convert.ToBase64String(kdf.GetBytes(32));
    }

    public static bool CheckHash(string password, string salt, string hash)
    {
        if (string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(hash)) return false;
        var a = HashPassword(password, salt);
        if (a.Length != hash.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ hash[i];
        return diff == 0;
    }

    // ---------------- device-only accounts (used when Firebase isn't set up) ----------------
    public static string SignUp(string name, string email, string password, string phone = null)
    {
        name = (name ?? "").Trim(); email = (email ?? "").Trim().ToLower();
        if (name.Length == 0) return "Please enter your name.";
        if (!ValidEmail(email)) return "Please enter a valid email.";
        var pw = CheckPassword(password); if (pw != null) return pw;
        var list = Load();
        if (list.accounts.Exists(a => a.email == email)) return "That email already has an account. Log in instead.";
        var salt = NewSalt();
        var acc = new Account { name = name, email = email, salt = salt, hash = HashPassword(password, salt), phone = phone };
        list.accounts.Add(acc);
        Save(list);
        SetCurrent(acc);
        return null;
    }

    public static string Login(string email, string password)
    {
        email = (email ?? "").Trim().ToLower();
        if (!ValidEmail(email)) return "Please enter a valid email.";
        if (string.IsNullOrEmpty(password)) return "Please enter your password.";
        var acc = Load().accounts.Find(a => a.email == email);
        if (acc == null || !CheckHash(password, acc.salt, acc.hash)) return "Wrong email or password.";
        SetCurrent(acc);
        return null;
    }

    // after Firebase confirms the account: remember it on this device too (with the same hash)
    public static void UseAccount(string name, string email, string salt, string hash)
    {
        email = (email ?? "").Trim().ToLower();
        var list = Load();
        var acc = list.accounts.Find(a => a.email == email);
        if (acc == null) { acc = new Account { email = email }; list.accounts.Add(acc); }
        acc.name = name; acc.salt = salt; acc.hash = hash;
        Save(list);
        SetCurrent(acc);
    }

    public static void PlayAsGuest()
    {
        Current = null; IsGuest = true;
        PlayerPrefs.DeleteKey(CURRENT);
    }

    public static void LogOut()
    {
        Current = null; IsGuest = false;
        PlayerPrefs.DeleteKey(CURRENT);
    }

    // remembers the last logged-in player on this browser/device
    public static void RestoreSession()
    {
        var email = PlayerPrefs.GetString(CURRENT, "");
        if (email.Length == 0) return;
        var acc = Load().accounts.Find(a => a.email == email);
        if (acc != null) SetCurrent(acc);
    }

    // wipes every account saved on this device (old email-only ones too)
    public static void ClearDeviceAccounts()
    {
        foreach (var k in new[] { KEY, CURRENT, "nyp_oh_accounts", "nyp_oh_current_email" }) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        Current = null; IsGuest = false;
    }

    static void SetCurrent(Account acc)
    {
        Current = acc; IsGuest = false;
        PlayerPrefs.SetString(CURRENT, acc.email);
        PlayerPrefs.Save();
    }
}
