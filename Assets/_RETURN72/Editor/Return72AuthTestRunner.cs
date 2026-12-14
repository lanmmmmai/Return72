using System;
using System.Collections.Generic;
using System.IO;
using RETURN72.Auth;
using UnityEditor;
using UnityEngine;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Bộ 16 Test Case tự động kiểm thử đầy đủ: Đăng ký, Đăng nhập, Google/Facebook,
    /// bảo mật băm mật khẩu SHA-256, lưu trữ dữ liệu JSON bền vững và lưu tiến độ từng tài khoản.
    /// Chạy trực tiếp trong Unity qua menu: RETURN72 -> Auth & Data -> Run All Login Test Cases
    /// </summary>
    public static class Return72AuthTestRunner
    {
        private static string CreateTempTestDbPath(string testName)
        {
            string dir = Path.Combine(Path.GetTempPath(), "RETURN72_AuthTests");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"{testName}_{Guid.NewGuid():N}.json");
            return path;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        [MenuItem("RETURN72/Auth & Data/Run All Login Test Cases (16 Tests)")]
        public static void RunAllTests()
        {
            var tests = new List<(string name, Action body)>
            {
                ("TC01_Register_ValidMail_Success", TC01_Register_ValidMail_Success),
                ("TC02_Register_EmptyAccount_Fails", TC02_Register_EmptyAccount_Fails),
                ("TC03_Register_InvalidMailFormat_Fails", TC03_Register_InvalidMailFormat_Fails),
                ("TC04_Register_PasswordTooShort_Fails", TC04_Register_PasswordTooShort_Fails),
                ("TC05_Register_PasswordMismatch_Fails", TC05_Register_PasswordMismatch_Fails),
                ("TC06_Register_DuplicateMail_CaseInsensitive_Fails", TC06_Register_DuplicateMail_CaseInsensitive_Fails),
                ("TC07_Login_ValidCredentials_Success", TC07_Login_ValidCredentials_Success),
                ("TC08_Login_CaseInsensitiveAndTrim_Success", TC08_Login_CaseInsensitiveAndTrim_Success),
                ("TC09_Login_WrongPassword_Fails", TC09_Login_WrongPassword_Fails),
                ("TC10_Login_NonExistentAccount_Fails", TC10_Login_NonExistentAccount_Fails),
                ("TC11_Login_EmptyFields_Fails", TC11_Login_EmptyFields_Fails),
                ("TC12_SocialLogin_Google_CreatesAndPersists", TC12_SocialLogin_Google_CreatesAndPersists),
                ("TC13_SocialLogin_Facebook_CreatesAndPersists", TC13_SocialLogin_Facebook_CreatesAndPersists),
                ("TC14_DataPersistence_SurvivesAppRestart", TC14_DataPersistence_SurvivesAppRestart),
                ("TC15_PlayerProgress_SaveAndReloadPerAccount", TC15_PlayerProgress_SaveAndReloadPerAccount),
                ("TC16_Logout_ClearsSession_KeepsSavedData", TC16_Logout_ClearsSession_KeepsSavedData),
            };

            int passed = 0;
            var failures = new List<string>();

            foreach (var (name, body) in tests)
            {
                try
                {
                    body();
                    passed++;
                    Debug.Log($"<color=#5EE67E>[PASS]</color> {name}");
                }
                catch (Exception ex)
                {
                    failures.Add($"{name}: {ex.Message}");
                    Debug.LogError($"[FAIL] {name} -> {ex.Message}");
                }
            }

            string summary = $"Kết quả Test Đăng nhập & Lưu trữ Dữ liệu RETURN 72:\nPASS: {passed}/{tests.Count}\nFAIL: {failures.Count}";
            if (failures.Count > 0)
            {
                summary += "\n\nChi tiết lỗi:\n- " + string.Join("\n- ", failures);
            }
            Debug.Log($"[RETURN72 Auth Tests] {passed}/{tests.Count} PASSED.");
            EditorUtility.DisplayDialog("RETURN 72 - Kết quả Test Cases", summary, "Đóng");
        }

        [MenuItem("RETURN72/Auth & Data/Test Supabase Cloud Connection")]
        public static async void TestSupabaseConnection()
        {
            var (ok, detail) = await Return72SupabaseClient.TestConnectionAsync();
            if (ok)
            {
                Debug.Log($"[RETURN72 Supabase] Kết nối thành công tới {Return72SupabaseClient.SupabaseUrl}!\n{detail}");
                EditorUtility.DisplayDialog(
                    "RETURN 72 - Supabase Cloud",
                    $"Kết nối Supabase THÀNH CÔNG!\nURL: {Return72SupabaseClient.SupabaseUrl}\n\nXem chi tiết nhà cung cấp Auth (Email/Google/Facebook) trong Console.",
                    "OK"
                );
            }
            else
            {
                Debug.LogError($"[RETURN72 Supabase] Kết nối thất bại: {detail}");
                EditorUtility.DisplayDialog("RETURN 72 - Supabase Cloud", $"Kết nối thất bại:\n{detail}", "Đóng");
            }
        }

        [MenuItem("RETURN72/Auth & Data/Open Saved Data Folder")]
        public static void OpenSavedDataFolder()
        {
            string path = Return72AuthStore.DefaultStoragePath;
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(File.Exists(path) ? path : dir);
        }

        private static void RunIsolated(string testName, Action<Return72AuthStore, string> action)
        {
            string path = CreateTempTestDbPath(testName);
            try
            {
                var store = new Return72AuthStore(path);
                action(store, path);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private static void TC01_Register_ValidMail_Success() => RunIsolated(nameof(TC01_Register_ValidMail_Success), (store, path) =>
        {
            var res = store.RegisterWithMail("hai1972@gmail.com", "quangtri72", "quangtri72");
            Assert(res.Success && res.Code == AuthErrorCode.None, "Đăng ký hợp lệ phải thành công.");
            Assert(res.Account != null && res.Account.email == "hai1972@gmail.com", "Email lưu phải khớp.");
            Assert(!string.IsNullOrEmpty(res.Account.passwordHash) && res.Account.passwordHash != "quangtri72", "Mật khẩu phải được băm SHA-256, không lưu thô.");
            Assert(File.Exists(path), "File JSON lưu trữ phải được tạo trên đĩa.");
            Assert(store.GetActiveAccount()?.email == "hai1972@gmail.com", "Phiên đăng nhập phải tự kích hoạt sau khi đăng ký.");
        });

        private static void TC02_Register_EmptyAccount_Fails() => RunIsolated(nameof(TC02_Register_EmptyAccount_Fails), (store, _) =>
        {
            var res = store.RegisterWithMail("   ", "123456", "123456");
            Assert(!res.Success && res.Code == AuthErrorCode.EmptyEmail, "Tài khoản rỗng phải trả về EmptyEmail.");
        });

        private static void TC03_Register_InvalidMailFormat_Fails() => RunIsolated(nameof(TC03_Register_InvalidMailFormat_Fails), (store, _) =>
        {
            string[] badEmails = { "khongco_acong", "abc@", "@gmail.com", "a@b", "user@domain.", "co khoang@gmail.com" };
            foreach (string bad in badEmails)
            {
                var res = store.RegisterWithMail(bad, "123456", "123456");
                Assert(!res.Success && res.Code == AuthErrorCode.InvalidEmailFormat, $"Email sai '{bad}' phải bị từ chối.");
            }
        });

        private static void TC04_Register_PasswordTooShort_Fails() => RunIsolated(nameof(TC04_Register_PasswordTooShort_Fails), (store, _) =>
        {
            var res = store.RegisterWithMail("user@gmail.com", "12345", "12345");
            Assert(!res.Success && res.Code == AuthErrorCode.PasswordTooShort, "Mật khẩu < 6 ký tự phải bị từ chối.");
        });

        private static void TC05_Register_PasswordMismatch_Fails() => RunIsolated(nameof(TC05_Register_PasswordMismatch_Fails), (store, _) =>
        {
            var res = store.RegisterWithMail("user@gmail.com", "123456", "654321");
            Assert(!res.Success && res.Code == AuthErrorCode.PasswordMismatch, "Xác nhận mật khẩu sai phải trả về PasswordMismatch.");
        });

        private static void TC06_Register_DuplicateMail_CaseInsensitive_Fails() => RunIsolated(nameof(TC06_Register_DuplicateMail_CaseInsensitive_Fails), (store, _) =>
        {
            Assert(store.RegisterWithMail("sinhvien@gmail.com", "123456", "123456").Success, "Đăng ký lần 1 phải thành công.");
            var dup = store.RegisterWithMail("SINHVIEN@GMAIL.COM", "abcdef", "abcdef");
            Assert(!dup.Success && dup.Code == AuthErrorCode.EmailAlreadyExists, "Đăng ký trùng (khác hoa/thường) phải bị chặn.");
            Assert(store.AccountCount == 1, "Không được tạo bản ghi trùng lặp.");
        });

        private static void TC07_Login_ValidCredentials_Success() => RunIsolated(nameof(TC07_Login_ValidCredentials_Success), (store, _) =>
        {
            store.RegisterWithMail("hai@gmail.com", "matkhau72", "matkhau72");
            store.Logout();
            var login = store.LoginWithMail("hai@gmail.com", "matkhau72");
            Assert(login.Success && login.Account.loginCount == 2, "Đăng nhập đúng phải thành công và tăng loginCount lên 2.");
        });

        private static void TC08_Login_CaseInsensitiveAndTrim_Success() => RunIsolated(nameof(TC08_Login_CaseInsensitiveAndTrim_Success), (store, _) =>
        {
            store.RegisterWithMail("quangtri@gmail.com", "pass1234", "pass1234");
            store.Logout();
            var login = store.LoginWithMail("  QuangTri@GMAIL.com  ", "pass1234");
            Assert(login.Success, "Đăng nhập có khoảng trắng/chữ hoa phải vẫn hợp lệ.");
        });

        private static void TC09_Login_WrongPassword_Fails() => RunIsolated(nameof(TC09_Login_WrongPassword_Fails), (store, _) =>
        {
            store.RegisterWithMail("hai@gmail.com", "dung1234", "dung1234");
            store.Logout();
            var login = store.LoginWithMail("hai@gmail.com", "sai_pass");
            Assert(!login.Success && login.Code == AuthErrorCode.WrongPassword, "Sai mật khẩu phải trả về WrongPassword.");
        });

        private static void TC10_Login_NonExistentAccount_Fails() => RunIsolated(nameof(TC10_Login_NonExistentAccount_Fails), (store, _) =>
        {
            var login = store.LoginWithMail("chuatontai@gmail.com", "123456");
            Assert(!login.Success && login.Code == AuthErrorCode.AccountNotFound, "Tài khoản chưa đăng ký phải trả về AccountNotFound.");
        });

        private static void TC11_Login_EmptyFields_Fails() => RunIsolated(nameof(TC11_Login_EmptyFields_Fails), (store, _) =>
        {
            Assert(store.LoginWithMail("", "123456").Code == AuthErrorCode.EmptyEmail, "Email trống phải thất bại.");
            Assert(store.LoginWithMail("a@gmail.com", "").Code == AuthErrorCode.PasswordTooShort, "Mật khẩu trống phải thất bại.");
        });

        private static void TC12_SocialLogin_Google_CreatesAndPersists() => RunIsolated(nameof(TC12_SocialLogin_Google_CreatesAndPersists), (store, _) =>
        {
            var first = store.LoginWithSocial("google", "player.gg@gmail.com", "Chiến Sĩ GG");
            Assert(first.Success && first.Account.provider == "google" && first.Account.loginCount == 1, "Đăng nhập Google lần 1 phải tạo tài khoản.");
            var second = store.LoginWithSocial("google", "player.gg@gmail.com", "Chiến Sĩ GG");
            Assert(second.Success && second.Account.loginCount == 2 && store.AccountCount == 1, "Đăng nhập Google lần 2 phải dùng lại tài khoản cũ.");
        });

        private static void TC13_SocialLogin_Facebook_CreatesAndPersists() => RunIsolated(nameof(TC13_SocialLogin_Facebook_CreatesAndPersists), (store, _) =>
        {
            var first = store.LoginWithSocial("facebook", "player.fb@fb.com", "Chiến Sĩ FB");
            Assert(first.Success && first.Account.provider == "facebook" && first.Account.loginCount == 1, "Đăng nhập Facebook lần 1 phải tạo tài khoản.");
            var bad = store.LoginWithSocial("twitter", "x@x.com", "X");
            Assert(!bad.Success && bad.Code == AuthErrorCode.InvalidProvider, "Nhà cung cấp không hợp lệ phải bị từ chối.");
        });

        private static void TC14_DataPersistence_SurvivesAppRestart() => RunIsolated(nameof(TC14_DataPersistence_SurvivesAppRestart), (store, path) =>
        {
            store.RegisterWithMail("luutru@gmail.com", "secret72", "secret72");

            // Giả lập tắt game và mở lại (khởi tạo một Return72AuthStore mới đọc từ cùng file JSON)
            var reloadedStore = new Return72AuthStore(path);
            Assert(reloadedStore.AccountCount == 1, "Sau khi mở lại game phải giữ nguyên 1 tài khoản.");
            Assert(reloadedStore.GetActiveAccount()?.email == "luutru@gmail.com", "Phiên đăng nhập phải được khôi phục sau khi mở lại.");
            Assert(reloadedStore.LoginWithMail("luutru@gmail.com", "secret72").Success, "Đăng nhập lại sau khi mở app phải thành công.");
        });

        private static void TC15_PlayerProgress_SaveAndReloadPerAccount() => RunIsolated(nameof(TC15_PlayerProgress_SaveAndReloadPerAccount), (store, path) =>
        {
            store.RegisterWithMail("player1@gmail.com", "123456", "123456");
            var saveRes = store.SaveActivePlayerProgress(
                chapter: "Chương 2: 81 Ngày Đêm",
                sceneName: "GB_Walls_Prototype",
                checkpointId: "dai_tuong_niem",
                playerPos: new Vector3(1.5f, 0.2f, 48.0f),
                addPlayTimeSeconds: 325.5f,
                completedQuestId: "Q01_VuotCauDa"
            );
            Assert(saveRes.Success, "Lưu tiến độ chơi phải thành công.");

            // Mở lại store từ đĩa để xác nhận dữ liệu tiến độ không bị mất
            var reloaded = new Return72AuthStore(path);
            var acc = reloaded.GetActiveAccount();
            Assert(acc != null, "Phải đọc lại được tài khoản đang hoạt động.");
            Assert(acc.currentChapter == "Chương 2: 81 Ngày Đêm", "Chương hiện tại phải được lưu.");
            Assert(acc.checkpointId == "dai_tuong_niem", "Checkpoint phải được lưu.");
            Assert(Mathf.Approximately(acc.playerPosZ, 48.0f), "Tọa độ nhân vật phải được lưu chính xác.");
            Assert(acc.playTimeSeconds >= 325f, "Thời gian chơi phải được lưu.");
            Assert(acc.completedQuests.Contains("Q01_VuotCauDa"), "Danh sách nhiệm vụ đã hoàn thành phải được lưu.");
        });

        private static void TC16_Logout_ClearsSession_KeepsSavedData() => RunIsolated(nameof(TC16_Logout_ClearsSession_KeepsSavedData), (store, path) =>
        {
            store.RegisterWithMail("keepme@gmail.com", "123456", "123456");
            store.SaveActivePlayerProgress("Chương 1", "GB_Walls_Prototype", "cong_thanh", Vector3.zero, 60f, "Q00_Intro");
            store.Logout();

            var reloaded = new Return72AuthStore(path);
            Assert(reloaded.GetActiveAccount() == null, "Sau khi đăng xuất không còn phiên đang mở.");
            Assert(reloaded.FindAccount("keepme@gmail.com") != null, "Tài khoản và tiến độ vẫn phải còn nguyên trong file lưu.");
            Assert(reloaded.FindAccount("keepme@gmail.com").completedQuests.Contains("Q00_Intro"), "Tiến độ cũ không bị mất khi đăng xuất.");
        });
    }
}
