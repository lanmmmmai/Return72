using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace RETURN72.Auth
{
    [Serializable]
    internal class SupabaseAuthPayload
    {
        public string email;
        public string password;
    }

    [Serializable]
    internal class SupabaseVerifyOtpPayload
    {
        public string type;
        public string email;
        public string token;
    }

    [Serializable]
    internal class SupabaseResendOtpPayload
    {
        public string type;
        public string email;
    }

    [Serializable]
    internal class SupabaseRecoverPayload
    {
        public string email;
    }

    [Serializable]
    internal class SupabaseUpdatePasswordPayload
    {
        public string password;
    }

    [Serializable]
    internal class SupabaseUserDto
    {
        public string id;
        public string email;
        public SupabaseAppMetadataDto app_metadata;
        public SupabaseUserMetadataDto user_metadata;
    }

    [Serializable]
    internal class SupabaseAppMetadataDto
    {
        public string provider;
    }

    [Serializable]
    internal class SupabaseUserMetadataDto
    {
        public string full_name;
        public string name;
        public string email;
    }

    [Serializable]
    internal class SupabaseSettingsDto
    {
        public SupabaseExternalDto external;
    }

    [Serializable]
    internal class SupabaseExternalDto
    {
        public bool google;
        public bool facebook;
    }

    [Serializable]
    internal class SupabaseAuthResponseDto
    {
        public string access_token;
        public string refresh_token;
        public string token_type;
        public int expires_in;
        public SupabaseUserDto user;
        // Trường hợp đăng ký bật xác nhận email, Supabase trả về user ở root
        public string id;
        public string email;
        // Trường lỗi
        public string error;
        public string error_description;
        public string msg;
        public string message;
    }

    [Serializable]
    internal class SupabasePlayerSaveRow
    {
        public string user_id;
        public string email;
        public string display_name;
        public string provider;
        public string current_chapter;
        public string last_scene_name;
        public string checkpoint_id;
        public float player_pos_x;
        public float player_pos_y;
        public float player_pos_z;
        public float play_time_seconds;
        public string[] completed_quests;
        public int login_count;
    }

    [Serializable]
    internal class SupabasePlayerSaveListWrapper
    {
        public SupabasePlayerSaveRow[] items;
    }

    public struct CloudAuthResult
    {
        public bool Success;
        public bool NeedsEmailConfirmation;
        public string Message;
        public string UserId;
        public string Email;
        public string AccessToken;
        public Return72AccountRecord Account;
    }

    /// <summary>
    /// Kết nối trực tiếp tới Supabase Auth & PostgreSQL (PostgREST) bằng UnityWebRequest.
    /// Chạy mượt trên WebGL (link chơi online), Android, iOS và macOS Editor mà không cần cài SDK nặng.
    /// Tự động đồng bộ song song với Return72AuthStore cục bộ làm bộ đệm offline.
    /// </summary>
    public static class Return72SupabaseClient
    {
        public const string SupabaseUrl = "https://zqwqtlhuovleggoqiode.supabase.co";
        public const string SupabasePublishableKey = "sb_publishable_kV9Vr_EipjwPGP9ZV3SpVA_zoHBH_vT";
        public const string AppDeepLinkScheme = "return72";
        public const string AppRedirectUri = "return72://auth/callback";

        public static string CurrentAccessToken { get; private set; } = "";
        public static string CurrentUserId { get; private set; } = "";
        public static string CurrentUserEmail { get; private set; } = "";

        public static string GetOAuthAuthorizeUrl(string provider, string redirectTo = null)
        {
            string p = (provider ?? "").Trim().ToLowerInvariant();
            string targetRedirect = string.IsNullOrWhiteSpace(redirectTo) ? AppRedirectUri : redirectTo;
            string url = $"{SupabaseUrl}/auth/v1/authorize?provider={UnityWebRequest.EscapeURL(p)}&redirect_to={UnityWebRequest.EscapeURL(targetRedirect)}";
            return url;
        }

        /// <summary>
        /// Hỏi máy chủ xem Google/Facebook đã được bật chưa, để báo lỗi trong game thay vì mở trang lỗi JSON trên trình duyệt.
        /// Trả về null nếu không kết nối được (khi đó vẫn cho mở trang đăng nhập).
        /// </summary>
        public static async Task<bool?> IsProviderEnabledAsync(string provider)
        {
            using (var req = UnityWebRequest.Get($"{SupabaseUrl}/auth/v1/settings"))
            {
                req.SetRequestHeader("apikey", SupabasePublishableKey);
                req.timeout = 8;
                await SendRequestAsync(req);
                if (req.result != UnityWebRequest.Result.Success) return null;
                var dto = SafeParse<SupabaseSettingsDto>(req.downloadHandler?.text ?? "");
                if (dto?.external == null) return null;
                string p = (provider ?? "").Trim().ToLowerInvariant();
                return p == "google" ? dto.external.google : p == "facebook" ? dto.external.facebook : false;
            }
        }

        /// <summary>Lấy (và xoá) phiên đăng nhập mà trang r72_auth_callback.html gửi lên theo sid. Null nếu chưa có.</summary>
        public static async Task<string> TakeWebHandoffAsync(string sid)
        {
            using (var req = new UnityWebRequest($"{SupabaseUrl}/rest/v1/rpc/r72_handoff_take", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"p_sid\":\"" + sid + "\"}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", SupabasePublishableKey);
                req.timeout = 10;
                await SendRequestAsync(req);
                if (req.result != UnityWebRequest.Result.Success) return null;
                string t = (req.downloadHandler?.text ?? "").Trim();
                if (t.Length < 2 || t == "null" || t[0] != '"') return null;
                return t.Substring(1, t.Length - 2).Replace("\\\"", "\"").Replace("\\/", "/").Replace("\\\\", "\\");
            }
        }

        public static async Task<(bool ok, string detail)> TestConnectionAsync()
        {
            using (var req = UnityWebRequest.Get($"{SupabaseUrl}/auth/v1/settings"))
            {
                req.SetRequestHeader("apikey", SupabasePublishableKey);
                await SendRequestAsync(req);

                if (req.result == UnityWebRequest.Result.Success)
                {
                    return (true, req.downloadHandler.text);
                }
                return (false, $"HTTP {req.responseCode}: {req.error} | {req.downloadHandler?.text}");
            }
        }

        public static async Task<CloudAuthResult> SignUpWithMailAsync(string rawEmail, string password, string confirmPassword)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email))
                return new CloudAuthResult { Success = false, Message = "Vui lòng nhập tài khoản." };
            if (!Return72AuthStore.IsValidMailFormat(email))
                return new CloudAuthResult { Success = false, Message = "Tài khoản phải đúng định dạng mail (vd: tenban@gmail.com)." };
            if (string.IsNullOrEmpty(password) || password.Length < 6)
                return new CloudAuthResult { Success = false, Message = "Mật khẩu phải có ít nhất 6 ký tự." };
            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
                return new CloudAuthResult { Success = false, Message = "Mật khẩu xác nhận không khớp." };

            string body = JsonUtility.ToJson(new SupabaseAuthPayload { email = email, password = password });
            string signupUrl = $"{SupabaseUrl}/auth/v1/signup";
            using (var req = CreateJsonPost(signupUrl, body))
            {
                await SendRequestAsync(req);
                string respText = req.downloadHandler?.text ?? "";

                if (req.result != UnityWebRequest.Result.Success)
                {
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = TranslateSupabaseError(respText, req.error)
                    };
                }

                var dto = SafeParse<SupabaseAuthResponseDto>(respText);
                string uid = !string.IsNullOrEmpty(dto?.user?.id) ? dto.user.id : (dto?.id ?? "");
                string token = dto?.access_token ?? "";

                // Lưu bản sao cục bộ làm cache offline
                var localRes = Return72AuthStore.Instance.RegisterWithMail(email, password, confirmPassword);
                var acc = localRes.Account ?? Return72AuthStore.Instance.FindAccount(email);

                if (!string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(uid))
                {
                    CurrentAccessToken = token;
                    CurrentUserId = uid;
                    CurrentUserEmail = email;
                    if (acc != null)
                    {
                        await UpsertCloudSaveAsync(token, uid, acc);
                    }
                    return new CloudAuthResult
                    {
                        Success = true,
                        NeedsEmailConfirmation = false,
                        UserId = uid,
                        Email = email,
                        AccessToken = token,
                        Account = acc,
                        Message = $"Đăng ký thành công! Chào mừng {email}."
                    };
                }

                return new CloudAuthResult
                {
                    Success = true,
                    NeedsEmailConfirmation = true,
                    UserId = uid,
                    Email = email,
                    Account = acc,
                    Message = "Đã gửi mã OTP 6 số về email! Hãy kiểm tra hộp thư và nhập mã 6 số để xác nhận."
                };
            }
        }

        /// <summary>
        /// Xác thực tài khoản bằng mã OTP 6 số gửi qua email (POST /auth/v1/verify).
        /// </summary>
        public static async Task<CloudAuthResult> VerifyEmailOtpAsync(string rawEmail, string rawOtpCode)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            string otp = (rawOtpCode ?? "").Trim();
            if (string.IsNullOrEmpty(email) || !email.Contains("@"))
            {
                return new CloudAuthResult { Success = false, Message = "Email xác nhận không hợp lệ." };
            }

            if (otp.Length != 6)
            {
                return new CloudAuthResult { Success = false, Message = "Vui lòng nhập đủ 6 chữ số mã OTP." };
            }
            for (int i = 0; i < otp.Length; i++)
            {
                if (!char.IsDigit(otp[i]))
                {
                    return new CloudAuthResult { Success = false, Message = "Mã OTP chỉ được gồm 6 chữ số (0-9)." };
                }
            }

            string[] otpTypes = { "signup", "email" };
            string lastErrorJson = "";
            string lastReqError = "";

            for (int t = 0; t < otpTypes.Length; t++)
            {
                string body = JsonUtility.ToJson(new SupabaseVerifyOtpPayload
                {
                    type = otpTypes[t],
                    email = email,
                    token = otp
                });

                using (var req = CreateJsonPost($"{SupabaseUrl}/auth/v1/verify", body))
                {
                    await SendRequestAsync(req);

                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        lastErrorJson = req.downloadHandler?.text ?? "";
                        lastReqError = req.error ?? "";
                        continue;
                    }

                    var dto = SafeParse<SupabaseAuthResponseDto>(req.downloadHandler?.text ?? "");
                    string uid = dto?.user?.id ?? "";
                    if (string.IsNullOrEmpty(dto?.access_token) || string.IsNullOrEmpty(uid))
                    {
                        lastErrorJson = req.downloadHandler?.text ?? "";
                        continue;
                    }

                    CurrentAccessToken = dto.access_token;
                    CurrentUserId = uid;
                    CurrentUserEmail = email;

                    var localAcc = Return72AuthStore.Instance.FindAccount(email);
                    if (localAcc == null)
                    {
                        localAcc = Return72AuthStore.Instance.LoginWithSocial("mail", email, email.Split('@')[0]).Account;
                    }

                    var cloudSave = await LoadCloudSaveAsync(dto.access_token, uid);
                    if (cloudSave != null && localAcc != null)
                    {
                        Return72AuthStore.Instance.SaveActivePlayerProgress(
                            chapter: cloudSave.current_chapter,
                            sceneName: cloudSave.last_scene_name,
                            checkpointId: cloudSave.checkpoint_id,
                            playerPos: new Vector3(cloudSave.player_pos_x, cloudSave.player_pos_y, cloudSave.player_pos_z),
                            addPlayTimeSeconds: 0f
                        );
                    }
                    else if (localAcc != null)
                    {
                        await UpsertCloudSaveAsync(dto.access_token, uid, localAcc);
                    }

                    return new CloudAuthResult
                    {
                        Success = true,
                        NeedsEmailConfirmation = false,
                        UserId = uid,
                        Email = email,
                        AccessToken = dto.access_token,
                        Account = localAcc,
                        Message = "Xác nhận OTP thành công! Đang vào Thành cổ..."
                    };
                }
            }

            return new CloudAuthResult
            {
                Success = false,
                Message = TranslateSupabaseError(lastErrorJson, "Xác nhận mã OTP thất bại (" + lastReqError + ").")
            };
        }

        /// <summary>
        /// Gửi lại mã OTP 6 số về email đăng ký (POST /auth/v1/resend).
        /// </summary>
        public static async Task<CloudAuthResult> ResendEmailOtpAsync(string rawEmail)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email) || !email.Contains("@"))
            {
                return new CloudAuthResult { Success = false, Message = "Email không hợp lệ để gửi lại mã OTP." };
            }

            string body = JsonUtility.ToJson(new SupabaseResendOtpPayload
            {
                type = "signup",
                email = email
            });

            using (var req = CreateJsonPost($"{SupabaseUrl}/auth/v1/resend", body))
            {
                await SendRequestAsync(req);
                if (req.result != UnityWebRequest.Result.Success)
                {
                    string errBody = req.downloadHandler?.text ?? "";
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = TranslateSupabaseError(errBody, "Không thể gửi lại mã OTP lúc này.")
                    };
                }

                return new CloudAuthResult
                {
                    Success = true,
                    NeedsEmailConfirmation = true,
                    Email = email,
                    Message = $"Đã gửi lại mã OTP 6 số tới {email}. Hãy kiểm tra hộp thư."
                };
            }
        }

        /// <summary>
        /// Gửi yêu cầu đặt lại mật khẩu (POST /auth/v1/recover) để Supabase gửi mã OTP 6 số khôi phục về email.
        /// </summary>
        public static async Task<CloudAuthResult> RequestPasswordResetAsync(string rawEmail)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email))
                return new CloudAuthResult { Success = false, Message = "Vui lòng nhập tài khoản email để đặt lại mật khẩu." };
            if (!Return72AuthStore.IsValidMailFormat(email))
                return new CloudAuthResult { Success = false, Message = "Định dạng email không hợp lệ (vd: tenban@gmail.com)." };

            string body = JsonUtility.ToJson(new SupabaseRecoverPayload { email = email });
            using (var req = CreateJsonPost($"{SupabaseUrl}/auth/v1/recover", body))
            {
                await SendRequestAsync(req);
                if (req.result != UnityWebRequest.Result.Success)
                {
                    string errBody = req.downloadHandler?.text ?? "";
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = TranslateSupabaseError(errBody, "Không thể gửi yêu cầu đặt lại mật khẩu lúc này.")
                    };
                }

                return new CloudAuthResult
                {
                    Success = true,
                    NeedsEmailConfirmation = true,
                    Email = email,
                    Message = $"Đã gửi mã OTP 6 số đặt lại mật khẩu tới {email}. Hãy kiểm tra hộp thư."
                };
            }
        }

        /// <summary>
        /// Xác thực mã OTP 6 số khôi phục mật khẩu (POST /auth/v1/verify với type=recovery) rồi cập nhật mật khẩu mới (PUT /auth/v1/user).
        /// </summary>
        public static async Task<CloudAuthResult> VerifyRecoveryOtpAndResetPasswordAsync(
            string rawEmail,
            string rawOtpCode,
            string newPassword,
            string confirmNewPassword)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            string otp = (rawOtpCode ?? "").Trim();
            if (string.IsNullOrEmpty(email) || !Return72AuthStore.IsValidMailFormat(email))
                return new CloudAuthResult { Success = false, Message = "Email khôi phục không hợp lệ." };
            if (otp.Length != 6)
                return new CloudAuthResult { Success = false, Message = "Vui lòng nhập đủ 6 chữ số mã OTP trong email." };
            for (int i = 0; i < otp.Length; i++)
            {
                if (!char.IsDigit(otp[i]))
                    return new CloudAuthResult { Success = false, Message = "Mã OTP chỉ được gồm 6 chữ số (0-9)." };
            }
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
                return new CloudAuthResult { Success = false, Message = "Mật khẩu mới phải có ít nhất 6 ký tự." };
            if (!string.Equals(newPassword, confirmNewPassword, StringComparison.Ordinal))
                return new CloudAuthResult { Success = false, Message = "Mật khẩu mới xác nhận không khớp." };

            string[] recoveryTypes = { "recovery", "email" };
            string accessToken = "";
            string uid = "";
            string lastErrorJson = "";
            string lastReqError = "";

            for (int t = 0; t < recoveryTypes.Length; t++)
            {
                string verifyBody = JsonUtility.ToJson(new SupabaseVerifyOtpPayload
                {
                    type = recoveryTypes[t],
                    email = email,
                    token = otp
                });

                using (var req = CreateJsonPost($"{SupabaseUrl}/auth/v1/verify", verifyBody))
                {
                    await SendRequestAsync(req);
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        lastErrorJson = req.downloadHandler?.text ?? "";
                        lastReqError = req.error ?? "";
                        continue;
                    }

                    var dto = SafeParse<SupabaseAuthResponseDto>(req.downloadHandler?.text ?? "");
                    if (!string.IsNullOrEmpty(dto?.access_token))
                    {
                        accessToken = dto.access_token;
                        uid = dto?.user?.id ?? dto?.id ?? "";
                        break;
                    }
                    lastErrorJson = req.downloadHandler?.text ?? "";
                }
            }

            if (string.IsNullOrEmpty(accessToken))
            {
                return new CloudAuthResult
                {
                    Success = false,
                    Message = TranslateSupabaseError(lastErrorJson, "Xác thực mã OTP khôi phục thất bại (" + lastReqError + ").")
                };
            }

            string updateBody = JsonUtility.ToJson(new SupabaseUpdatePasswordPayload { password = newPassword });
            using (var putReq = CreateJsonPut($"{SupabaseUrl}/auth/v1/user", updateBody, accessToken))
            {
                await SendRequestAsync(putReq);
                if (putReq.result != UnityWebRequest.Result.Success)
                {
                    string errText = putReq.downloadHandler?.text ?? "";
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = TranslateSupabaseError(errText, "Không thể cập nhật mật khẩu mới.")
                    };
                }
            }

            CurrentAccessToken = accessToken;
            CurrentUserId = uid;
            CurrentUserEmail = email;

            var localAcc = Return72AuthStore.Instance.UpdatePassword(email, newPassword).Account;
            if (!string.IsNullOrEmpty(uid))
            {
                var cloudSave = await LoadCloudSaveAsync(accessToken, uid);
                if (cloudSave != null && localAcc != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: cloudSave.current_chapter,
                        sceneName: cloudSave.last_scene_name,
                        checkpointId: cloudSave.checkpoint_id,
                        playerPos: new Vector3(cloudSave.player_pos_x, cloudSave.player_pos_y, cloudSave.player_pos_z),
                        addPlayTimeSeconds: 0f
                    );
                }
            }

            return new CloudAuthResult
            {
                Success = true,
                NeedsEmailConfirmation = false,
                UserId = uid,
                Email = email,
                AccessToken = accessToken,
                Account = Return72AuthStore.Instance.GetActiveAccount(),
                Message = "Đặt lại mật khẩu thành công! Đang đăng nhập vào Thành cổ..."
            };
        }

        /// <summary>
        /// Xử lý Deep Link khi người chơi bấm link xác nhận trong Mail (return72://auth/callback#access_token=...)
        /// hoặc quay về từ Google/Facebook OAuth để tự động đăng nhập vào game.
        /// </summary>
        public static async Task<CloudAuthResult> HandleDeepLinkAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(AppDeepLinkScheme + "://", StringComparison.OrdinalIgnoreCase))
            {
                return new CloudAuthResult { Success = false, Message = "" };
            }

            var parameters = ParseUrlParams(url);
            if (parameters.TryGetValue("error_description", out string errDesc) && !string.IsNullOrEmpty(errDesc))
            {
                return new CloudAuthResult { Success = false, Message = "Xác nhận thất bại: " + errDesc };
            }
            if (parameters.TryGetValue("error", out string errCode) && !string.IsNullOrEmpty(errCode))
            {
                return new CloudAuthResult { Success = false, Message = "Lỗi xác nhận: " + errCode };
            }

            if (!parameters.TryGetValue("access_token", out string accessToken) || string.IsNullOrEmpty(accessToken))
            {
                return new CloudAuthResult
                {
                    Success = false,
                    Message = "Đã quay lại app! Hãy đăng nhập bằng tài khoản vừa xác nhận."
                };
            }

            // Gọi /auth/v1/user bằng access_token để lấy thông tin user đã xác thực từ Supabase
            using (var req = UnityWebRequest.Get($"{SupabaseUrl}/auth/v1/user"))
            {
                req.SetRequestHeader("apikey", SupabasePublishableKey);
                req.SetRequestHeader("Authorization", "Bearer " + accessToken);
                await SendRequestAsync(req);

                if (req.result != UnityWebRequest.Result.Success)
                {
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = "Không thể xác thực phiên từ link: " + (req.error ?? "")
                    };
                }

                var userDto = SafeParse<SupabaseUserDto>(req.downloadHandler?.text ?? "");
                string uid = userDto?.id ?? "";
                string provider = (userDto?.app_metadata?.provider ?? "").Trim().ToLowerInvariant();
                bool isSocial = provider == "google" || provider == "facebook";
                string email = Return72AuthStore.NormalizeEmail(userDto?.email ?? userDto?.user_metadata?.email ?? "");
                // Facebook có thể không trả email (người chơi đăng ký Facebook bằng số điện thoại):
                // vẫn cho vào game, dùng địa chỉ nội bộ theo id Supabase để giữ tiến trình.
                if (string.IsNullOrEmpty(email) && isSocial && !string.IsNullOrEmpty(uid))
                {
                    email = $"{provider}.{uid}@users.return72.app";
                }
                if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(email))
                {
                    return new CloudAuthResult { Success = false, Message = "Không đọc được thông tin tài khoản từ link xác nhận." };
                }

                CurrentAccessToken = accessToken;
                CurrentUserId = uid;
                CurrentUserEmail = email;

                // Đăng nhập Google/Facebook: chưa có tài khoản thì tự tạo, có rồi thì đăng nhập luôn (không cần đăng ký trước).
                // Link xác nhận mail: dùng tài khoản đã đăng ký trên máy, nếu không có thì tạo mới.
                string metaName = userDto?.user_metadata?.full_name;
                if (string.IsNullOrWhiteSpace(metaName)) metaName = userDto?.user_metadata?.name;
                if (string.IsNullOrWhiteSpace(metaName)) metaName = email.Split('@')[0];

                Return72AccountRecord localAcc = null;
                if (isSocial)
                {
                    localAcc = Return72AuthStore.Instance.LoginWithSocial(provider, email, metaName).Account;
                }
                else
                {
                    localAcc = Return72AuthStore.Instance.FindAccount(email);
                    if (localAcc == null)
                        localAcc = Return72AuthStore.Instance.LoginWithSocial("google", email, metaName).Account;
                    else
                        Return72AuthStore.Instance.ActivateSession(email);
                }

                var cloudSave = await LoadCloudSaveAsync(accessToken, uid);
                if (cloudSave != null && localAcc != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: cloudSave.current_chapter,
                        sceneName: cloudSave.last_scene_name,
                        checkpointId: cloudSave.checkpoint_id,
                        playerPos: new Vector3(cloudSave.player_pos_x, cloudSave.player_pos_y, cloudSave.player_pos_z),
                        addPlayTimeSeconds: 0f
                    );
                }
                else if (localAcc != null)
                {
                    await UpsertCloudSaveAsync(accessToken, uid, localAcc);
                }

                return new CloudAuthResult
                {
                    Success = true,
                    NeedsEmailConfirmation = false,
                    UserId = uid,
                    Email = email,
                    AccessToken = accessToken,
                    Account = Return72AuthStore.Instance.GetActiveAccount(),
                    Message = isSocial
                        ? $"Đăng nhập {(provider == "google" ? "Google" : "Facebook")} thành công! Chào mừng {metaName}."
                        : $"Xác nhận mail thành công! Chào mừng {email}."
                };
            }
        }

        private static Dictionary<string, string> ParseUrlParams(string url)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int qIdx = url.IndexOf('?');
            int hIdx = url.IndexOf('#');
            if (qIdx >= 0)
            {
                int end = hIdx > qIdx ? hIdx : url.Length;
                AddQuerySegment(dict, url.Substring(qIdx + 1, end - qIdx - 1));
            }
            if (hIdx >= 0 && hIdx + 1 < url.Length)
            {
                AddQuerySegment(dict, url.Substring(hIdx + 1));
            }
            return dict;
        }

        private static void AddQuerySegment(Dictionary<string, string> dict, string segment)
        {
            if (string.IsNullOrEmpty(segment)) return;
            string[] pairs = segment.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = UnityWebRequest.UnEscapeURL(pairs[i].Substring(0, eq));
                string v = UnityWebRequest.UnEscapeURL(pairs[i].Substring(eq + 1));
                dict[k] = v;
            }
        }

        public static async Task<CloudAuthResult> SignInWithMailAsync(string rawEmail, string password)
        {
            string email = Return72AuthStore.NormalizeEmail(rawEmail);
            if (string.IsNullOrEmpty(email))
                return new CloudAuthResult { Success = false, Message = "Vui lòng nhập tài khoản." };
            if (!Return72AuthStore.IsValidMailFormat(email))
                return new CloudAuthResult { Success = false, Message = "Định dạng tài khoản không hợp lệ." };
            if (string.IsNullOrEmpty(password) || password.Length < 6)
                return new CloudAuthResult { Success = false, Message = "Mật khẩu phải có ít nhất 6 ký tự." };

            string body = JsonUtility.ToJson(new SupabaseAuthPayload { email = email, password = password });
            using (var req = CreateJsonPost($"{SupabaseUrl}/auth/v1/token?grant_type=password", body))
            {
                await SendRequestAsync(req);
                string respText = req.downloadHandler?.text ?? "";

                if (req.result != UnityWebRequest.Result.Success)
                {
                    return new CloudAuthResult
                    {
                        Success = false,
                        Message = TranslateSupabaseError(respText, req.error)
                    };
                }

                var dto = SafeParse<SupabaseAuthResponseDto>(respText);
                string uid = dto?.user?.id ?? "";
                string token = dto?.access_token ?? "";
                if (string.IsNullOrEmpty(token))
                {
                    return new CloudAuthResult { Success = false, Message = "Không nhận được phiên đăng nhập từ máy chủ." };
                }

                CurrentAccessToken = token;
                CurrentUserId = uid;
                CurrentUserEmail = email;

                // Đồng bộ cache cục bộ + tải tiến độ chơi mới nhất từ Supabase Cloud
                var localAcc = Return72AuthStore.Instance.FindAccount(email);
                if (localAcc == null)
                {
                    localAcc = Return72AuthStore.Instance.RegisterWithMail(email, password, password).Account;
                }
                else
                {
                    Return72AuthStore.Instance.LoginWithMail(email, password);
                }

                var cloudSave = await LoadCloudSaveAsync(token, uid);
                if (cloudSave != null && localAcc != null)
                {
                    Return72AuthStore.Instance.SaveActivePlayerProgress(
                        chapter: cloudSave.current_chapter,
                        sceneName: cloudSave.last_scene_name,
                        checkpointId: cloudSave.checkpoint_id,
                        playerPos: new Vector3(cloudSave.player_pos_x, cloudSave.player_pos_y, cloudSave.player_pos_z),
                        addPlayTimeSeconds: 0f
                    );
                }
                else if (localAcc != null)
                {
                    await UpsertCloudSaveAsync(token, uid, localAcc);
                }

                return new CloudAuthResult
                {
                    Success = true,
                    UserId = uid,
                    Email = email,
                    AccessToken = token,
                    Account = Return72AuthStore.Instance.GetActiveAccount(),
                    Message = $"Đăng nhập thành công! Xin chào {email}."
                };
            }
        }

        public static async Task<bool> UpsertCloudSaveAsync(string accessToken, string userId, Return72AccountRecord record)
        {
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(userId) || record == null) return false;

            var row = new SupabasePlayerSaveRow
            {
                user_id = userId,
                email = record.email,
                display_name = record.displayName,
                provider = record.provider,
                current_chapter = record.currentChapter,
                last_scene_name = record.lastSceneName,
                checkpoint_id = record.checkpointId,
                player_pos_x = record.playerPosX,
                player_pos_y = record.playerPosY,
                player_pos_z = record.playerPosZ,
                play_time_seconds = record.playTimeSeconds,
                completed_quests = record.completedQuests != null ? record.completedQuests.ToArray() : Array.Empty<string>(),
                login_count = Mathf.Max(1, record.loginCount)
            };

            string json = JsonUtility.ToJson(row);
            using (var req = CreateJsonPost($"{SupabaseUrl}/rest/v1/player_saves", json, accessToken))
            {
                req.SetRequestHeader("Prefer", "resolution=merge-duplicates,return=minimal");
                await SendRequestAsync(req);
                if (req.result == UnityWebRequest.Result.Success)
                {
                    return true;
                }
                Debug.LogWarning($"[RETURN72 CloudSave] Chưa ghi được bảng player_saves (hãy chắc chắn đã chạy supabase_schema.sql): HTTP {req.responseCode} - {req.downloadHandler?.text}");
                return false;
            }
        }

        internal static async Task<SupabasePlayerSaveRow> LoadCloudSaveAsync(string accessToken, string userId)
        {
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(userId)) return null;

            string url = $"{SupabaseUrl}/rest/v1/player_saves?user_id=eq.{UnityWebRequest.EscapeURL(userId)}&select=*";
            using (var req = UnityWebRequest.Get(url))
            {
                req.SetRequestHeader("apikey", SupabasePublishableKey);
                req.SetRequestHeader("Authorization", "Bearer " + accessToken);
                await SendRequestAsync(req);

                if (req.result != UnityWebRequest.Result.Success) return null;
                string raw = req.downloadHandler?.text ?? "[]";
                string wrapped = "{\"items\":" + raw + "}";
                var list = SafeParse<SupabasePlayerSaveListWrapper>(wrapped);
                return (list != null && list.items != null && list.items.Length > 0) ? list.items[0] : null;
            }
        }

        private static UnityWebRequest CreateJsonPost(string url, string jsonBody, string bearerToken = null)
        {
            var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", SupabasePublishableKey);
            if (!string.IsNullOrEmpty(bearerToken))
            {
                req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
            }
            return req;
        }

        private static UnityWebRequest CreateJsonPut(string url, string jsonBody, string bearerToken)
        {
            var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPUT);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", SupabasePublishableKey);
            if (!string.IsNullOrEmpty(bearerToken))
            {
                req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
            }
            return req;
        }

        private static Task SendRequestAsync(UnityWebRequest req)
        {
            var tcs = new TaskCompletionSource<bool>();
            var op = req.SendWebRequest();
            op.completed += _ => tcs.TrySetResult(true);
            return tcs.Task;
        }

        private static T SafeParse<T>(string json) where T : class
        {
            try
            {
                return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<T>(json);
            }
            catch
            {
                return null;
            }
        }

        private static string TranslateSupabaseError(string responseJson, string fallbackError)
        {
            var dto = SafeParse<SupabaseAuthResponseDto>(responseJson);
            string raw = dto?.msg ?? dto?.error_description ?? dto?.message ?? dto?.error ?? fallbackError ?? "";
            string lower = raw.ToLowerInvariant();

            if (lower.Contains("invalid login credentials"))
                return "Sai tài khoản hoặc mật khẩu.";
            if (lower.Contains("email not confirmed"))
                return "Tài khoản chưa xác nhận email. Vui lòng nhập mã OTP 6 số đã gửi tới hộp thư.";
            if (lower.Contains("otp_expired") || lower.Contains("token has expired") || lower.Contains("expired"))
                return "Mã OTP đã hết hạn. Vui lòng bấm Gửi lại mã OTP.";
            if (lower.Contains("otp") || lower.Contains("invalid token") || lower.Contains("token is invalid"))
                return "Mã OTP không đúng. Vui lòng kiểm tra lại 6 chữ số trong email.";
            if (lower.Contains("user already registered") || lower.Contains("already exists"))
                return "Tài khoản này đã được đăng ký. Vui lòng chuyển sang Đăng nhập.";
            if (lower.Contains("password") && lower.Contains("6"))
                return "Mật khẩu phải có ít nhất 6 ký tự.";
            if (lower.Contains("rate limit"))
                return "Thao tác quá nhanh, vui lòng đợi ít giây rồi thử lại.";
            if (string.IsNullOrWhiteSpace(raw))
                return "Không kết nối được máy chủ. Kiểm tra lại mạng.";

            return "Lỗi máy chủ: " + raw;
        }
    }
}
