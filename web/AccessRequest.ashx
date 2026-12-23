<%@ WebHandler Language="C#" Class="AccessRequestHandler" %>

using System;
using System.Collections.Generic;
using System.Web;
using System.Web.Configuration;
using System.Web.Script.Serialization;
using System.Web.SessionState;

// Giris ekranindaki "Kullanici Talebi Olustur" ucu. OTURUMSUZ: yalniz POST + ayni site; hiz siniri AccessRequests.SendCode icinde.
// op=code: dogrulama kodu gonderir (token doner) / op=submit: token + kod dogruysa talebi kaydeder.
public class AccessRequestHandler : IHttpHandler, IReadOnlySessionState
{
    public bool IsReusable { get { return false; } }

    public void ProcessRequest(HttpContext ctx)
    {
        HttpRequest q = ctx.Request; ctx.Response.Cache.SetCacheability(HttpCacheability.NoCache);
        Uri refr = q.UrlReferrer;
        if (!string.Equals(q.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase) || refr == null || !string.Equals(refr.Host, q.Url.Host, StringComparison.OrdinalIgnoreCase)) { Out(ctx, "İstek kaynağı doğrulanamadı.", null, null); return; }
        if (!AccessRequests.Ready()) { Out(ctx, AccessRequests.ErrGeneric, null, null); return; }
        try
        {
            AccessReq r; string err = AccessRequests.Read(q, out r);
            if (err != null) { Out(ctx, err, null, null); return; }
            string op = q.Form["op"] ?? "", res;
            if (op == "code") { err = AccessRequests.SendCode(q, r, out res); Out(ctx, err, "token", res); }
            else if (op == "submit")
            {
                string baseUrl = (WebConfigurationManager.AppSettings["Site.BaseUrl"] ?? "").Trim();
                if (baseUrl.Length == 0) baseUrl = q.Url.GetLeftPart(UriPartial.Authority);
                err = AccessRequests.Submit(r, q.Form["token"], q.Form["code"], baseUrl.TrimEnd('/'), out res); Out(ctx, err, "result", res);
            }
            else Out(ctx, AccessRequests.ErrGeneric, null, null);
        }
        catch { Out(ctx, AccessRequests.ErrGeneric, null, null); }   // herkese acik uc: hata ayrintisi gosterilmez
    }

    static void Out(HttpContext ctx, string err, string key, string val)
    {
        ctx.Response.ContentType = "application/json";
        Dictionary<string, object> d = new Dictionary<string, object>(); d["ok"] = err == null; d["error"] = err; if (key != null) d[key] = val;
        ctx.Response.Write(new JavaScriptSerializer().Serialize(d));
    }
}
