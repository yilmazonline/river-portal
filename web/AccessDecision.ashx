<%@ WebHandler Language="C#" Class="AccessDecisionHandler" %>

using System;
using System.Collections.Generic;
using System.Web;
using System.Web.Configuration;
using System.Web.Script.Serialization;
using System.Web.SessionState;

// Kullanici talepleri: approve (kullaniciyi olusturur, giris bilgilerini gonderir) / reject (sebebi bildirir).
// Yetki Kullanici Olustur ekraniyla ayni (Auth.IsVendor). POST + ayni site.
public class AccessDecisionHandler : IHttpHandler, IRequiresSessionState
{
    public bool IsReusable { get { return false; } }

    public void ProcessRequest(HttpContext ctx)
    {
        HttpRequest q = ctx.Request; ctx.Response.Cache.SetCacheability(HttpCacheability.NoCache);
        if (!Auth.IsLoggedIn) { ctx.Response.StatusCode = 401; Out(ctx, "Oturumunuz kapanmış. Sayfayı yenileyip yeniden giriş yapın.", false); return; }
        if (!Auth.IsVendor) { ctx.Response.StatusCode = 403; Out(ctx, "Bu işlem için yetkiniz yok.", false); return; }
        Uri refr = q.UrlReferrer;
        if (!string.Equals(q.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase) || refr == null || !string.Equals(refr.Host, q.Url.Host, StringComparison.OrdinalIgnoreCase)) { Out(ctx, "İstek kaynağı doğrulanamadı.", false); return; }
        if (!AccessRequests.Ready()) { Out(ctx, "Kullanıcı talepleri tabloları bulunamadı: database\\69_access_requests.sql dosyasını çalıştırın.", false); return; }
        try
        {
            int id, cid; int.TryParse(q.Form["id"], out id); int.TryParse(q.Form["company"], out cid);
            string op = q.Form["op"] ?? "", err; bool mailed = false;
            if (op == "approve")
            {
                string baseUrl = (WebConfigurationManager.AppSettings["Site.BaseUrl"] ?? "").Trim();
                if (baseUrl.Length == 0) baseUrl = q.Url.GetLeftPart(UriPartial.Authority);
                err = AccessRequests.Approve(id, q.Form["type"] ?? "", cid, q.Form["role"] ?? "", q.Form["culture"], Auth.UserId, baseUrl.TrimEnd('/'), out mailed);
            }
            else if (op == "reject") err = AccessRequests.Reject(id, q.Unvalidated.Form["reason"], Auth.UserId, out mailed);
            else err = "Bilinmeyen işlem.";
            Out(ctx, err, mailed);
        }
        catch (Exception ex) { Out(ctx, "İşlem tamamlanamadı: " + ex.Message, false); }
    }

    static void Out(HttpContext ctx, string err, bool mailed)
    {
        ctx.Response.ContentType = "application/json"; ctx.Response.TrySkipIisCustomErrors = true;
        Dictionary<string, object> d = new Dictionary<string, object>(); d["ok"] = err == null; d["error"] = err; d["mailed"] = mailed;
        ctx.Response.Write(new JavaScriptSerializer().Serialize(d));
    }
}
