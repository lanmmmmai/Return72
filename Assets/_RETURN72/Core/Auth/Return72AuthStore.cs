using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RETURN72.Auth
{
    public enum AuthErrorCode
    {
        None = 0,
        EmptyEmail = 1,
        InvalidEmailFormat = 2,
        PasswordTooShort = 3,
        PasswordMismatch = 4,
        EmailAlreadyExists = 5,
        AccountNotFound = 6,
        WrongPassword = 7,
        InvalidProvider = 8,
        NoActiveSession = 9
    }

    [Serializable]
    public class Return72AccountRecord
    {
        public string email;
        public string displayName;
        public string provider; // "mail", "google", "facebook"
        public bool nameChosen; // true khi người chơi đã tự đặt tên nhân vật (mặc định nhân vật tên Hải)
        public string passwordSalt;
        public string passwordHash;
        public string createdAtUtc;
        public string lastLoginAtUtc;
        public int loginCount;

        // Dữ liệu tiến độ chơi game lưu riêng theo từng tài khoản
        public string currentChapter = "Chương 1: Thành cổ Quảng Trị";
        public string lastSceneName = "GB_Walls_Prototype";
        public string checkpointId = "gate_entrance";
        public float playerPosX;
        public float playerPosY;
        public float playerPosZ;
        public float playTimeSeconds;
        public List<string> completedQuests = new List<string>();
    }

    [Serializable]
    public class Return72AccountDatabase
    {
        public int schemaVersion = 1;
        public string activeSessionEmail = "";
        public List<Return72AccountRecord> accounts = new List<Return72AccountRecord>();
    }

    public struct AuthResult
    {
        public bool Success;
        public AuthErrorCode Code;
        public string Message;
        public Return72AccountRecord Account;

        public static AuthResult Ok(string message, Return72AccountRecord account) =>
            new AuthResult { Success = true, Code = AuthErrorCode.None, Message = message, Account = account };

        public static AuthResult Fail(AuthErrorCode code, string message) =>
            new AuthResult { Success = false, Code = code, Message = message, Account = null };
    }

    /// <summary>
    /// Hệ thống lưu trữ tài khoản & dữ liệu tiến độ người chơi RETURN 72 xuống file JSON bền vững
    /// (Application.persistentDataPath/return72_userdata.json) — hoạt động trên macOS, Android & iOS.
    /// Mật khẩu được băm bằng SHA-256 + muối (salt) riêng cho từng tài khoản.
    /// </summary>
    public class Return72AuthStore
    {
        private static Return72AuthStore _instance;
        public static Return72AuthStore Instance => _instance ?? (_instance = new Return72AuthStore(DefaultStoragePath));

        public static string DefaultStoragePath => Path.Combine(Application.persistentDataPath, "return72_userdata.json");

        public string StoragePath { get; }
        private Return72AccountDatabase _db;

        public Return72AuthStore(string customStoragePath = null)
        {
            StoragePath = string.IsNullOrEmpty(customStoragePath) ? DefaultStoragePath : customStoragePath;
            ReloadFromDisk();
        }

        public static string NormalizeEmail(string email)
        {
            return string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
        }

        public static bool IsValidMailFormat(string rawEmail)
        {
            string email = NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email) || email.Contains(" ")) return false;
            int atIdx = email.IndexOf('@');
            if (atIdx <= 0 || atIdx != email.LastIndexOf('@') || atIdx >= email.Length - 3) return false;
            int dotIdx = email.IndexOf('.', atIdx + 1);
            if (dotIdx <= atIdx + 1 || dotIdx >= email.Length - 1) return false;
            if (email.EndsWith(".")) return false;
            return true;
        }

        public void ReloadFromDisk()
        {
            try
            {
                if (File.Exists(StoragePath))
                {
                    string json = File.ReadAllText(StoragePath, Encoding.UTF8);
                    _db = JsonUtility.FromJson<Return72AccountDatabase>(json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RETURN72 Auth] Không thể đọc file lưu trữ ({StoragePath}), tạo mới database: {ex.Message}");
                _db = null;
            }

            if (_db == null)
            {
                _db = new Return72AccountDatabase();
            }
            if (_db.accounts == null)
            {
                _db.accounts = new List<Return72AccountRecord>();
            }
        }

        public void SaveToDisk()
        {
            string dir = Path.GetDirectoryName(StoragePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonUtility.ToJson(_db, true);
            File.WriteAllText(StoragePath, json, Encoding.UTF8);
        }

        public int AccountCount => _db.accounts.Count;

        public Return72AccountRecord FindAccount(string rawEmail)
        {
            string email = NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email)) return null;
            for (int i = 0; i < _db.accounts.Count; i++)
            {
                if (string.Equals(_db.accounts[i].email, email, StringComparison.OrdinalIgnoreCase))
                {
                    return _db.accounts[i];
                }
            }
            return null;
        }

        public Return72AccountRecord GetActiveAccount()
        {
            if (string.IsNullOrEmpty(_db.activeSessionEmail)) return null;
            return FindAccount(_db.activeSessionEmail);
        }

        public AuthResult RegisterWithMail(string rawEmail, string password, string confirmPassword)
        {
            string email = NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email))
            {
                return AuthResult.Fail(AuthErrorCode.EmptyEmail, "Vui lòng nhập tài khoản.");
            }
            if (!IsValidMailFormat(email))
            {
                return AuthResult.Fail(AuthErrorCode.InvalidEmailFormat, "Tài khoản phải đúng định dạng mail (vd: tenban@gmail.com).");
            }
            if (string.IsNullOrEmpty(password) || password.Length < 6)
            {
                return AuthResult.Fail(AuthErrorCode.PasswordTooShort, "Mật khẩu phải có ít nhất 6 ký tự.");
            }
            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                return AuthResult.Fail(AuthErrorCode.PasswordMismatch, "Mật khẩu xác nhận không khớp.");
            }
            if (FindAccount(email) != null)
            {
                return AuthResult.Fail(AuthErrorCode.EmailAlreadyExists, "Tài khoản này đã tồn tại. Vui lòng chuyển sang Đăng nhập.");
            }

            string salt = Guid.NewGuid().ToString("N");
            string nowUtc = DateTime.UtcNow.ToString("o");
            var record = new Return72AccountRecord
            {
                email = email,
                displayName = email.Split('@')[0],
                provider = "mail",
                passwordSalt = salt,
                passwordHash = ComputeSha256(salt + ":" + password),
                createdAtUtc = nowUtc,
                lastLoginAtUtc = nowUtc,
                loginCount = 1,
                completedQuests = new List<string>()
            };

            _db.accounts.Add(record);
            _db.activeSessionEmail = email;
            SaveToDisk();

            return AuthResult.Ok($"Tạo tài khoản thành công! Chào mừng {record.displayName}.", record);
        }

        public AuthResult LoginWithMail(string rawEmail, string password)
        {
            string email = NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email))
            {
                return AuthResult.Fail(AuthErrorCode.EmptyEmail, "Vui lòng nhập tài khoản.");
            }
            if (!IsValidMailFormat(email))
            {
                return AuthResult.Fail(AuthErrorCode.InvalidEmailFormat, "Định dạng tài khoản không hợp lệ.");
            }
            if (string.IsNullOrEmpty(password) || password.Length < 6)
            {
                return AuthResult.Fail(AuthErrorCode.PasswordTooShort, "Mật khẩu phải có ít nhất 6 ký tự.");
            }

            var record = FindAccount(email);
            if (record == null)
            {
                return AuthResult.Fail(AuthErrorCode.AccountNotFound, "Tài khoản chưa tồn tại. Hãy chọn Đăng ký.");
            }

            string expectedHash = ComputeSha256(record.passwordSalt + ":" + password);
            if (!string.Equals(record.passwordHash, expectedHash, StringComparison.Ordinal))
            {
                return AuthResult.Fail(AuthErrorCode.WrongPassword, "Sai mật khẩu. Vui lòng thử lại.");
            }

            record.loginCount++;
            record.lastLoginAtUtc = DateTime.UtcNow.ToString("o");
            _db.activeSessionEmail = record.email;
            SaveToDisk();

            return AuthResult.Ok($"Đăng nhập thành công! Xin chào {record.displayName}.", record);
        }

        public AuthResult UpdatePassword(string rawEmail, string newPassword)
        {
            string email = NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email) || !IsValidMailFormat(email))
            {
                return AuthResult.Fail(AuthErrorCode.InvalidEmailFormat, "Email không hợp lệ.");
            }
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                return AuthResult.Fail(AuthErrorCode.PasswordTooShort, "Mật khẩu mới phải có ít nhất 6 ký tự.");
            }

            var record = FindAccount(email);
            string salt = Guid.NewGuid().ToString("N");
            string nowUtc = DateTime.UtcNow.ToString("o");
            if (record == null)
            {
                record = new Return72AccountRecord
                {
                    email = email,
                    displayName = email.Split('@')[0],
                    provider = "mail",
                    passwordSalt = salt,
                    passwordHash = ComputeSha256(salt + ":" + newPassword),
                    createdAtUtc = nowUtc,
                    lastLoginAtUtc = nowUtc,
                    loginCount = 1,
                    completedQuests = new List<string>()
                };
                _db.accounts.Add(record);
            }
            else
            {
                record.passwordSalt = salt;
                record.passwordHash = ComputeSha256(salt + ":" + newPassword);
                record.lastLoginAtUtc = nowUtc;
                record.loginCount++;
            }

            _db.activeSessionEmail = record.email;
            SaveToDisk();
            return AuthResult.Ok("Đã cập nhật mật khẩu mới thành công.", record);
        }

        public AuthResult LoginWithSocial(string provider, string rawEmail, string displayName)
        {
            string normProvider = (provider ?? string.Empty).Trim().ToLowerInvariant();
            if (normProvider != "google" && normProvider != "facebook")
            {
                return AuthResult.Fail(AuthErrorCode.InvalidProvider, "Nhà cung cấp đăng nhập không được hỗ trợ.");
            }

            string email = NormalizeEmail(rawEmail);
            if (!IsValidMailFormat(email))
            {
                return AuthResult.Fail(AuthErrorCode.InvalidEmailFormat, "Tài khoản liên kết không hợp lệ.");
            }

            var record = FindAccount(email);
            string nowUtc = DateTime.UtcNow.ToString("o");
            if (record == null)
            {
                record = new Return72AccountRecord
                {
                    email = email,
                    displayName = string.IsNullOrWhiteSpace(displayName) ? email.Split('@')[0] : displayName.Trim(),
                    provider = normProvider,
                    passwordSalt = "",
                    passwordHash = "",
                    createdAtUtc = nowUtc,
                    lastLoginAtUtc = nowUtc,
                    loginCount = 1,
                    completedQuests = new List<string>()
                };
                _db.accounts.Add(record);
            }
            else
            {
                record.loginCount++;
                record.lastLoginAtUtc = nowUtc;
            }

            _db.activeSessionEmail = record.email;
            SaveToDisk();

            string providerLabel = normProvider == "google" ? "Google" : "Facebook";
            return AuthResult.Ok($"Đăng nhập {providerLabel} thành công! Xin chào {record.displayName}.", record);
        }

        /// <summary>Đặt tài khoản đã có trên máy làm phiên đang đăng nhập (dùng khi quay về từ link xác nhận mail).</summary>
        public bool ActivateSession(string rawEmail)
        {
            var record = FindAccount(NormalizeEmail(rawEmail));
            if (record == null) return false;
            record.loginCount++;
            record.lastLoginAtUtc = DateTime.UtcNow.ToString("o");
            _db.activeSessionEmail = record.email;
            SaveToDisk();
            return true;
        }

        public AuthResult SaveActivePlayerProgress(
            string chapter,
            string sceneName,
            string checkpointId,
            Vector3 playerPos,
            float addPlayTimeSeconds = 0f,
            string completedQuestId = null)
        {
            var record = GetActiveAccount();
            if (record == null)
            {
                return AuthResult.Fail(AuthErrorCode.NoActiveSession, "Chưa có tài khoản nào đang đăng nhập.");
            }

            if (!string.IsNullOrWhiteSpace(chapter)) record.currentChapter = chapter;
            if (!string.IsNullOrWhiteSpace(sceneName)) record.lastSceneName = sceneName;
            if (!string.IsNullOrWhiteSpace(checkpointId)) record.checkpointId = checkpointId;
            record.playerPosX = playerPos.x;
            record.playerPosY = playerPos.y;
            record.playerPosZ = playerPos.z;
            record.playTimeSeconds += Mathf.Max(0f, addPlayTimeSeconds);

            if (record.completedQuests == null) record.completedQuests = new List<string>();
            if (!string.IsNullOrWhiteSpace(completedQuestId) && !record.completedQuests.Contains(completedQuestId))
            {
                record.completedQuests.Add(completedQuestId);
            }

            SaveToDisk();
            return AuthResult.Ok("Đã lưu dữ liệu tiến độ người chơi.", record);
        }

        public const int MinNameLength = 2;
        public const int MaxNameLength = 16;

        /// <summary>Kiểm tra tên nhân vật: 2–16 ký tự, chỉ chữ cái (có dấu), số và khoảng trắng.</summary>
        public static string ValidateCharacterName(string rawName, out string cleaned)
        {
            cleaned = string.Join(" ", (rawName ?? string.Empty).Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
            if (cleaned.Length < MinNameLength) return $"Tên cần ít nhất {MinNameLength} ký tự.";
            if (cleaned.Length > MaxNameLength) return $"Tên tối đa {MaxNameLength} ký tự.";
            foreach (char c in cleaned)
            {
                if (!char.IsLetterOrDigit(c) && c != ' ') return "Tên chỉ gồm chữ, số và khoảng trắng.";
            }
            return null;
        }

        public AuthResult SetActiveCharacterName(string rawName)
        {
            var record = GetActiveAccount();
            if (record == null)
            {
                return AuthResult.Fail(AuthErrorCode.NoActiveSession, "Chưa có tài khoản nào đang đăng nhập.");
            }
            string error = ValidateCharacterName(rawName, out string cleaned);
            if (error != null) return AuthResult.Fail(AuthErrorCode.None, error);

            record.displayName = cleaned;
            record.nameChosen = true;
            SaveToDisk();
            return AuthResult.Ok($"Đã đổi tên thành {cleaned}.", record);
        }

        public void Logout()
        {
            _db.activeSessionEmail = "";
            SaveToDisk();
        }

        public void ClearAllData()
        {
            _db = new Return72AccountDatabase();
            if (File.Exists(StoragePath))
            {
                File.Delete(StoragePath);
            }
        }

        private static string ComputeSha256(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                {
                    sb.Append(bytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// Tên nhân vật người chơi dùng trong lời thoại, phụ đề và giao diện.
    /// Tài khoản chưa tự đặt tên thì nhân vật mang tên mặc định "Hải".
    /// </summary>
    public static class Return72PlayerName
    {
        public const string DefaultName = "Hải";

        public static string Current
        {
            get
            {
                var acc = Return72AuthStore.Instance.GetActiveAccount();
                return (acc != null && acc.nameChosen && !string.IsNullOrWhiteSpace(acc.displayName)) ? acc.displayName : DefaultName;
            }
        }

        public static bool NeedsToChooseName
        {
            get
            {
                var acc = Return72AuthStore.Instance.GetActiveAccount();
                return acc != null && !acc.nameChosen;
            }
        }

        /// <summary>Thay tên mặc định "Hải" trong câu thoại có sẵn bằng tên người chơi đã đặt.</summary>
        public static string Apply(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string name = Current;
            return name == DefaultName ? text : text.Replace(DefaultName, name);
        }
    }
}
