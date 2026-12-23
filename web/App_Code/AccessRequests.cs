using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Configuration;

public class AccessReq
{
    public int Id; public string Company, FullName, Phone, Email, JobRole, Culture; public DateTime CreatedAt;
}

// Kullanici talepleri (69. migration): giris ekranindan talep, e-posta dogrulama kodu, vendor onayi / reddi.
// Talep tarafi oturumsuz calisir (AccessRequest.ashx); onay ve ret yalniz Portal yetkisiyle (AccessDecision.ashx).
public static class AccessRequests
{
    const int CodeMinutes = 10, MaxAttempts = 5;
    const int PerEmailHour = 5, PerIpHour = 15, TotalHour = 120, ResendSeconds = 60;   // hiz sinirlari
    public const string ErrGeneric = "İşlem tamamlanamadı. Lütfen birkaç dakika sonra tekrar deneyin.";

    static volatile bool _ready;
    /// <summary>Tablolar var mi? Yoksa giris sayfasi ve vendor ana sayfasi bu ozelligi hic gostermez.</summary>
    public static bool Ready()
    {
        if (_ready) return true;
        try
        {
            using (SqlConnection c = Db.Open())
            using (SqlCommand q = new SqlCommand("SELECT CASE WHEN OBJECT_ID('dbo.AccessCodes','U') IS NOT NULL AND OBJECT_ID('dbo.AccessRequests','U') IS NOT NULL THEN 1 ELSE 0 END", c))
                _ready = (int)q.ExecuteScalar() == 1;
        }
        catch { return false; }
        return _ready;
    }

    // ================= girdi =================
    static string Clean(string s, int max)
    {
        s = Regex.Replace(s ?? "", @"[\s\p{C}]+", " ").Trim();
        return s.Length > max ? s.Substring(0, max).Trim() : s;
    }
    /// <summary>Formdaki alanlari temizler ve denetler; hata varsa kullaniciya gosterilecek metni dondurur</summary>
    public static string Read(HttpRequest q, out AccessReq r)
    {
        r = new AccessReq();
        r.Company = Clean(q.Unvalidated.Form["company"], 200);
        r.FullName = Clean(q.Unvalidated.Form["fullname"], 150);
        r.JobRole = Clean(q.Unvalidated.Form["jobrole"], 100);
        r.Phone = TicketPhone.Clean(q.Unvalidated.Form["phone"]);
        r.Email = (q.Unvalidated.Form["email"] ?? "").Trim().ToLowerInvariant();
        r.Culture = q.Form["culture"] == "en" ? "en" : "tr";
        if (r.Company.Length < 2) return "Firma adını yazın.";
        if (r.FullName.Length < 3 || r.FullName.IndexOf(' ') < 0) return "Adınızı ve soyadınızı yazın.";
        if (r.Phone == null) return "Geçerli bir telefon numarası yazın.";
        if (!EmailOk(r.Email)) return "Geçerli bir e-posta adresi yazın.";
        if (r.JobRole.Length < 2) return "Firmadaki rolünüzü yazın.";
        return null;
    }
    // Virgul / noktali virgul kabul edilmez: Mailer bunlari birden fazla alici sayar
    static bool EmailOk(string e)
    {
        return e.Length <= 256 && Regex.IsMatch(e, @"^[a-z0-9](?:[a-z0-9._%+\-]{0,63})@(?:[a-z0-9](?:[a-z0-9\-]{0,61}[a-z0-9])?\.)+[a-z]{2,24}$") && e.IndexOf("..", StringComparison.Ordinal) < 0;
    }

    // ================= ozet ve kod =================
    static string Mac(string text)
    {
        byte[] key = Encoding.UTF8.GetBytes("access|" + (WebConfigurationManager.AppSettings["Auth.CookieKey"] ?? "").Trim());
        using (HMACSHA256 h = new HMACSHA256(key)) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }
    static string CodeHash(Guid token, string code) { return Mac(token.ToString("N") + "|" + code); }
    static bool Same(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0;
    }
    static string NewCode()
    {
        byte[] b = new byte[4]; uint n;
        using (RNGCryptoServiceProvider g = new RNGCryptoServiceProvider())
            do { g.GetBytes(b); n = BitConverter.ToUInt32(b, 0); } while (n >= 4294000000u);   // esit dagilim
        return (n % 1000000).ToString("000000");
    }
    /// <summary>Istemci IP ozeti. Cloudflare arkasinda gercek adres CF-Connecting-IP basligindadir; IPv6'da /64 blogu esas alinir.
    /// Baslik sahte olsa da e-posta basina ve toplam sinir gecerli kalir.</summary>
    static string IpHash(HttpRequest q)
    {
        IPAddress ip;
        if (!IPAddress.TryParse((q.Headers["CF-Connecting-IP"] ?? "").Trim(), out ip)) IPAddress.TryParse(q.UserHostAddress ?? "", out ip);
        if (ip == null) return Mac("ip|?");
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        byte[] b = ip.GetAddressBytes();
        return Mac("ip|" + BitConverter.ToString(b, 0, ip.AddressFamily == AddressFamily.InterNetworkV6 ? 8 : b.Length));
    }

    // ================= talep tarafi (oturumsuz) =================
    /// <summary>Kod gonderir. Yanit, adresin portalda kayitli olup olmadigina gore DEGISMEZ.</summary>
    public static string SendCode(HttpRequest q, AccessReq r, out string token)
    {
        token = null; Guid t = Guid.NewGuid(); string code = NewCode();
        if (!Mailer.HasSmtp) return ErrGeneric;
        using (SqlConnection c = Db.Open())
        using (SqlTransaction tx = c.BeginTransaction())
        {
            // Sayim ve kayit tek sirada: es zamanli isteklerle sinir asilamaz
            using (SqlCommand k = new SqlCommand("DECLARE @r INT; EXEC @r = sp_getapplock @Resource = N'AccessCodes', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 5000; SELECT @r;", c, tx))
                if (Convert.ToInt32(k.ExecuteScalar()) < 0) return ErrGeneric;
            string iph = IpHash(q);
            using (SqlCommand s = new SqlCommand(
                "DELETE FROM dbo.AccessCodes WHERE CreatedAt < DATEADD(DAY, -2, SYSUTCDATETIME()); " +
                "SELECT ISNULL(SUM(CASE WHEN Email = @e THEN 1 ELSE 0 END), 0), ISNULL(SUM(CASE WHEN IpHash = @i THEN 1 ELSE 0 END), 0), COUNT(*), " +
                "ISNULL(SUM(CASE WHEN Email = @e AND CreatedAt > DATEADD(SECOND, -@s, SYSUTCDATETIME()) THEN 1 ELSE 0 END), 0) " +
                "FROM dbo.AccessCodes WHERE CreatedAt > DATEADD(HOUR, -1, SYSUTCDATETIME())", c, tx))
            {
                s.Parameters.AddWithValue("@e", r.Email); s.Parameters.AddWithValue("@i", iph); s.Parameters.AddWithValue("@s", ResendSeconds);
                using (SqlDataReader d = s.ExecuteReader())
                {
                    d.Read();
                    if (d.GetInt32(3) > 0) return "Yeni kod istemek için bir dakika bekleyin.";
                    if (d.GetInt32(0) >= PerEmailHour || d.GetInt32(1) >= PerIpHour || d.GetInt32(2) >= TotalHour) return "Çok fazla kod istendi. Lütfen bir saat sonra tekrar deneyin.";
                }
            }
            using (SqlCommand i = new SqlCommand("INSERT INTO dbo.AccessCodes (Token, Email, CodeHash, IpHash, ExpiresAt) VALUES (@t, @e, @h, @i, DATEADD(MINUTE, @m, SYSUTCDATETIME()))", c, tx))
            {
                i.Parameters.AddWithValue("@t", t); i.Parameters.AddWithValue("@e", r.Email); i.Parameters.AddWithValue("@h", CodeHash(t, code));
                i.Parameters.AddWithValue("@i", iph); i.Parameters.AddWithValue("@m", CodeMinutes); i.ExecuteNonQuery();
            }
            tx.Commit();
        }
        bool en = r.Culture == "en"; string err;
        if (!Mailer.SendTo(r.Email, en ? "River Portal · Your verification code" : "River Portalı · Doğrulama kodunuz", Emails.AccessCode(code, CodeMinutes, en), out err))
            return "Doğrulama kodu gönderilemedi. E-posta adresinizi kontrol edip bir dakika sonra tekrar deneyin.";
        token = t.ToString("N"); return null;
    }

    /// <summary>Kodu dogrular ve talebi kaydeder. E-posta formdan degil, kodun gonderildigi kayittan alinir.
    /// result: ok / pending (bekleyen talebi var) / exists (hesabi var; yalniz adresin sahibi gorebilir, kod dogrulandi)</summary>
    public static string Submit(AccessReq r, string token, string code, string baseUrl, out string result)
    {
        result = null; Guid t; code = Regex.Replace(code ?? "", @"\s", "");
        const string dead = "Kodun süresi doldu ya da çok fazla hatalı deneme yapıldı. Yeni kod isteyin.";
        if (!Regex.IsMatch(code, "^[0-9]{6}$")) return "E-postanıza gelen 6 haneli kodu yazın.";
        if (!Guid.TryParseExact(token ?? "", "N", out t)) return dead;
        using (SqlConnection c = Db.Open())
        {
            int id; string email, hash;
            // Deneme hakki karsilastirmadan ONCE ve tek komutta dusulur
            using (SqlCommand u = new SqlCommand("UPDATE dbo.AccessCodes SET Attempts = Attempts + 1 OUTPUT INSERTED.CodeId, INSERTED.Email, INSERTED.CodeHash WHERE Token = @t AND UsedAt IS NULL AND ExpiresAt > SYSUTCDATETIME() AND Attempts < @m", c))
            {
                u.Parameters.AddWithValue("@t", t); u.Parameters.AddWithValue("@m", MaxAttempts);
                using (SqlDataReader d = u.ExecuteReader())
                {
                    if (!d.Read()) return dead;
                    id = d.GetInt32(0); email = d.GetString(1); hash = d.GetString(2);
                }
            }
            if (!Same(hash, CodeHash(t, code))) return "Kod hatalı. E-postanıza gelen en son kodu yazın.";
            r.Email = email;
            bool exists = Repo.EmailExists(email);
            using (SqlTransaction tx = c.BeginTransaction())
            {
                using (SqlCommand u = new SqlCommand("UPDATE dbo.AccessCodes SET UsedAt = SYSUTCDATETIME() WHERE CodeId = @i AND UsedAt IS NULL", c, tx))
                { u.Parameters.AddWithValue("@i", id); if (u.ExecuteNonQuery() != 1) return dead; }
                if (exists) result = "exists";
                else using (SqlCommand i = new SqlCommand(
                    "INSERT INTO dbo.AccessRequests (CompanyName, FullName, Phone, Email, JobRole, Culture) SELECT @c, @n, @p, @e, @r, @l " +
                    "WHERE NOT EXISTS (SELECT 1 FROM dbo.AccessRequests WITH (UPDLOCK, HOLDLOCK) WHERE Email = @e AND Status = N'pending')", c, tx))
                {
                    i.Parameters.AddWithValue("@c", r.Company); i.Parameters.AddWithValue("@n", r.FullName); i.Parameters.AddWithValue("@p", r.Phone);
                    i.Parameters.AddWithValue("@e", r.Email); i.Parameters.AddWithValue("@r", r.JobRole); i.Parameters.AddWithValue("@l", r.Culture);
                    result = i.ExecuteNonQuery() == 1 ? "ok" : "pending";
                }
                tx.Commit();
            }
        }
        if (result == "ok")
        {
            string to = (WebConfigurationManager.AppSettings["Support.NotifyEmail"] ?? "").Trim(), err;
            if (to.Length == 0) to = "destek@river.com.tr";
            // E-posta gitmese de talep kayitlidir ve vendor ana sayfasinda gorunur
            Mailer.SendTo(to, "Yeni kullanıcı talebi · " + r.Company, Emails.AccessNew(r, baseUrl + "/Vendor.aspx#sec-access"), out err);
        }
        return null;
    }

    // ================= vendor tarafi =================
    public static List<AccessReq> Pending()
    {
        List<AccessReq> l = new List<AccessReq>();
        using (SqlConnection c = Db.Open())
        using (SqlCommand q = new SqlCommand("SELECT RequestId, CompanyName, FullName, Phone, Email, JobRole, Culture, CreatedAt FROM dbo.AccessRequests WHERE Status = N'pending' ORDER BY CreatedAt, RequestId", c))
        using (SqlDataReader d = q.ExecuteReader())
            while (d.Read())
            {
                AccessReq r = new AccessReq(); r.Id = d.GetInt32(0); r.Company = d.GetString(1); r.FullName = d.GetString(2); r.Phone = d.GetString(3);
                r.Email = d.GetString(4); r.JobRole = d.GetString(5); r.Culture = d.GetString(6); r.CreatedAt = d.GetDateTime(7); l.Add(r);
            }
        return l;
    }

    const string ErrDone = "Bu talep daha önce sonuçlandırılmış. Sayfayı yenileyin.";
    const string ErrEmail = "Bu e-posta adresiyle kayıtlı bir kullanıcı zaten var. Talebi, sebebini yazarak reddedin.";

    /// <summary>Kullaniciyi olusturur ve giris bilgilerini gonderir. Verilebilecek roller UserCreate.aspx'teki bayi / musteri rolleriyle sinirlidir;
    /// Fol personeli yetkisi buradan verilemez.</summary>
    public static string Approve(int id, string type, int companyId, string role, string culture, int byUser, string baseUrl, out bool mailed)
    {
        mailed = false; culture = culture == "en" ? "en" : "tr";
        bool partner = type == "Partner";
        if (!partner && type != "Customer") return "Kullanıcı tipini seçin.";
        CompanyLite co = null;
        foreach (CompanyLite x in Repo.GetCompaniesByType(type)) if (x.CompanyId == companyId) co = x;
        if (co == null) return "Listeden bir firma seçin.";
        if (partner ? (role != "PartnerAdmin" && role != "PartnerUser") : (role != "CustomerAdmin" && role != "CustomerUser")) return "Rol seçin.";

        string name, email, pwd = Fmt.NewPassword();
        using (SqlConnection c = Db.Open())
        using (SqlTransaction tx = c.BeginTransaction())
        {
            // Talebi once "onaylandi" yapan kazanir; ikinci onay satir bulamaz
            using (SqlCommand u = new SqlCommand("UPDATE dbo.AccessRequests SET Status = N'approved', DecidedBy = @b, DecidedAt = SYSUTCDATETIME(), CompanyId = @c, GrantedRole = @r OUTPUT INSERTED.FullName, INSERTED.Email WHERE RequestId = @i AND Status = N'pending'", c, tx))
            {
                u.Parameters.AddWithValue("@b", byUser); u.Parameters.AddWithValue("@c", companyId); u.Parameters.AddWithValue("@r", role); u.Parameters.AddWithValue("@i", id);
                using (SqlDataReader d = u.ExecuteReader()) { if (!d.Read()) return ErrDone; name = d.GetString(0); email = d.GetString(1); }
            }
            if (Repo.EmailExists(email)) return ErrEmail;   // using: commit yok, geri alinir
            int uid;
            try { uid = Repo.CreateUser(c, tx, companyId, name, email, PasswordHasher.Hash(pwd), role, culture, null); }
            catch (SqlException ex) { if (ex.Number == 2627 || ex.Number == 2601) return ErrEmail; throw; }
            using (SqlCommand u = new SqlCommand("UPDATE dbo.AccessRequests SET UserId = @u WHERE RequestId = @i", c, tx))
            { u.Parameters.AddWithValue("@u", uid); u.Parameters.AddWithValue("@i", id); u.ExecuteNonQuery(); }
            tx.Commit();
        }
        // Kullanici Olustur ekraniyla ayni hos geldin e-postasi (gizli kopya ayari dahil)
        try
        {
            string html = Emails.Welcome(name, email, pwd, co.Name, baseUrl + "/Login.aspx", partner ? "partner" : "customer", culture), err;
            string subj = culture == "en" ? "River Portal · Your account is ready" : "River Portalı · Hesabınız oluşturuldu";
            string bcc = (WebConfigurationManager.AppSettings["UserCreate.BccEmail"] ?? "").Trim();
            mailed = bcc.Length > 0 ? Mailer.SendToBcc(email, subj, html, bcc, out err) : Mailer.SendTo(email, subj, html, out err);
        }
        catch { }
        return null;
    }

    public static string Reject(int id, string reason, int byUser, out bool mailed)
    {
        mailed = false; reason = (reason ?? "").Trim();
        if (reason.Length < 5) return "Talep edene iletilecek onaylanmama sebebini yazın.";
        if (reason.Length > 1000) return "Sebep en fazla 1000 karakter olabilir.";
        string name, email; bool en;
        using (SqlConnection c = Db.Open())
        using (SqlCommand u = new SqlCommand("UPDATE dbo.AccessRequests SET Status = N'rejected', DecidedBy = @b, DecidedAt = SYSUTCDATETIME(), RejectReason = @s OUTPUT INSERTED.FullName, INSERTED.Email, INSERTED.Culture WHERE RequestId = @i AND Status = N'pending'", c))
        {
            u.Parameters.AddWithValue("@b", byUser); u.Parameters.AddWithValue("@s", reason); u.Parameters.AddWithValue("@i", id);
            using (SqlDataReader d = u.ExecuteReader()) { if (!d.Read()) return ErrDone; name = d.GetString(0); email = d.GetString(1); en = d.GetString(2) == "en"; }
        }
        string err;
        mailed = Mailer.SendTo(email, en ? "River Portal · About your user request" : "River Portalı · Kullanıcı talebiniz hakkında", Emails.AccessRejected(name, reason, en), out err);
        return null;
    }
}
