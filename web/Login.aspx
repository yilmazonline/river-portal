<%@ Page Language="C#" AutoEventWireup="true" CodeFile="Login.aspx.cs" Inherits="LoginPage" %><!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8" />
<script src="<%= ResolveUrl("~/js/i18n.js") %>?v=52"></script>
<meta name="viewport" content="width=device-width, initial-scale=1.0" />
<title>Asistan Portal · Giriş</title>
<link href="https://fonts.googleapis.com/css2?family=Sora:wght@400;600;700;800&family=Inter:wght@400;500;600&display=swap" rel="stylesheet" />
<link rel="stylesheet" href="css/site.css?v=172" />
<link rel="icon" type="image/svg+xml" href="assets/RIVER_AI_badge.svg" />
</head>
<body>
<div class="login-wrap">
  <div class="card login-card">
    <div class="login-logo"><img class="login-river" src="assets/RIVER_AI_black.png" alt="River AI" /></div>
    <h1>Asistan Portal</h1>

    <div class="login-top-toggles">
      <div class="theme-mini" id="loginTheme">
        <button type="button" data-theme-set="light"><span>Açık</span></button>
        <button type="button" data-theme-set="dark"><span>Koyu</span></button>
      </div>
      <div class="lang-mini">
        <label><input type="radio" name="culture" value="tr" checked="checked" /><span>TR</span></label>
        <label><input type="radio" name="culture" value="en" /><span>EN</span></label>
      </div>
    </div>

    <div id="loginView">
    <% if (ShowError) { %>
      <div class="login-err">E-posta veya parola hatalı.</div>
    <% } %>
    <% if (ShowForgotOk) { %>
      <div class="flash-ok" style="margin-bottom:14px;line-height:1.6">Eğer girdiğiniz e-posta adresi sistemde kayıtlıysa, şifre sıfırlama bağlantısı bu adrese gönderildi. Lütfen e-posta kutunuzu (ve gerekirse spam klasörünü) kontrol edin. Bağlantı 2 saat geçerlidir.</div>
    <% } %>

    <form method="post" action="Login.aspx">
      <div class="field">
        <label for="email">E-posta</label>
        <input id="email" name="email" type="email" autocomplete="username" required placeholder="ornek@firma.com" />
      </div>
      <div class="field">
        <label for="password">Parola</label>
        <input id="password" name="password" type="password" autocomplete="current-password" required placeholder="********" />
      </div>

      <button class="btn-login" type="submit">Giriş Yap</button>
    </form>

    <div style="text-align:center;margin-top:14px">
      <a href="#" id="forgotToggle" style="color:var(--muted);font-size:12.5px;text-decoration:none">Şifremi unuttum</a>
    </div>

    <form method="post" action="ForgotPassword.aspx" id="forgotForm" style="display:none;margin-top:12px">
      <div class="field">
        <label for="femail">Kayıtlı e-posta adresiniz</label>
        <input id="femail" name="email" type="email" required placeholder="ornek@firma.com" />
      </div>
      <button class="btn-login" type="submit">Şifre Sıfırlama Talebi Gönder</button>
    </form>

    <% if (CanRequest) { %>
    <div class="ar-cta">
      <span>Hesabınız yok mu?</span>
      <button type="button" class="btn-ghost" id="arOpen">Kullanıcı Talebi Oluştur</button>
    </div>
    <% } %>
    </div>

    <% if (CanRequest) { %>
    <div id="arView" class="ar-view" hidden>
      <h2 id="arTitle" tabindex="-1">Kullanıcı Talebi</h2>
      <div class="login-err" id="arErr" role="alert" hidden></div>

      <form id="arForm" data-noload="1" novalidate>
        <div class="field">
          <label for="arCompany">Firma Adı</label>
          <input id="arCompany" name="company" type="text" maxlength="200" autocomplete="organization" required />
        </div>
        <div class="field">
          <label for="arName">Ad Soyad</label>
          <input id="arName" name="fullname" type="text" maxlength="150" autocomplete="name" required />
        </div>
        <div class="field">
          <label for="arPhone">Telefon</label>
          <input id="arPhone" name="phone" type="tel" maxlength="30" autocomplete="tel" required />
        </div>
        <div class="field">
          <label for="arEmail">E-posta</label>
          <input id="arEmail" name="email" type="email" maxlength="256" autocomplete="email" required placeholder="ornek@firma.com" aria-describedby="arEmailHint" />
          <div class="ar-hint" id="arEmailHint">Kurumsal mail adresinizi giriniz</div>
        </div>
        <div class="field">
          <label for="arRole">Rol</label>
          <input id="arRole" name="jobrole" type="text" maxlength="100" autocomplete="organization-title" required placeholder="Örn. Satış Yöneticisi" />
        </div>
        <button class="btn-login" type="submit">Doğrulama Kodu Gönder</button>
      </form>

      <form id="arCodeForm" data-noload="1" novalidate hidden>
        <p class="ar-text">Doğrulama kodunu bu adrese gönderdik:<br /><b id="arTo" data-no-i18n="1"></b></p>
        <div class="field">
          <label for="arCode">Doğrulama kodu</label>
          <input id="arCode" name="code" class="ar-code" type="text" inputmode="numeric" maxlength="6" autocomplete="one-time-code" required />
          <div class="ar-hint">Kod 10 dakika geçerlidir. Gelmediyse spam klasörünü kontrol edin.</div>
        </div>
        <button class="btn-login" type="submit">Doğrula ve Talebi Gönder</button>
        <div class="ar-links">
          <button type="button" id="arEdit">Bilgileri düzenle</button>
          <button type="button" id="arResend"><span>Kodu yeniden gönder</span> <span id="arWait"></span></button>
        </div>
      </form>

      <div id="arDone" hidden>
        <div class="flash-ok ar-done" role="status">
          <p data-res="ok">Talebiniz alındı. Talebiniz onaylandığı takdirde giriş bilgileriniz e-posta adresinize iletilecektir.</p>
          <p data-res="pending">Bu e-posta adresiyle bekleyen bir talebiniz zaten var. Talebiniz onaylandığı takdirde giriş bilgileriniz e-posta adresinize iletilecektir.</p>
          <p data-res="exists">Bu e-posta adresiyle kayıtlı bir hesap zaten var. Giriş ekranındaki "Şifremi unuttum" bağlantısıyla şifrenizi yenileyebilirsiniz.</p>
        </div>
      </div>

      <div class="ar-links center"><button type="button" id="arBack">Giriş ekranına dön</button></div>
    </div>
    <% } %>

    <div class="login-fol"><img src="assets/fol_dark.png" alt="Fol Yazılım" /></div>
  </div>
</div>

<script>
  (function () {
    var t = document.getElementById('forgotToggle');
    var f = document.getElementById('forgotForm');
    if (t && f) t.addEventListener('click', function (e) {
      e.preventDefault();
      f.style.display = (f.style.display === 'none') ? 'block' : 'none';
    });
  })();
</script>
<script src="js/common.js?v=188"></script>
<% if (CanRequest) { %><script src="js/access-request.js?v=1"></script><% } %>
</body>
</html>
