/* Giris ekrani · Kullanici Talebi Olustur: bilgiler -> e-posta kodu -> sonuc. Metinlerin Ingilizcesi i18n.js sozlugunden gelir. */
(function () {
  var $ = function (id) { return document.getElementById(id); };
  var login = $('loginView'), view = $('arView'), form = $('arForm'), codeForm = $('arCodeForm'), done = $('arDone'), err = $('arErr'), open = $('arOpen');
  if (!view || !open) return;
  var FAIL = 'İşlem tamamlanamadı. Lütfen birkaç dakika sonra tekrar deneyin.';
  var token = null, busy = false, timer = null;

  function show(step) {
    form.hidden = step !== 'form'; codeForm.hidden = step !== 'code'; done.hidden = step !== 'done'; setErr(null);
  }
  function setErr(t) { err.hidden = !t; err.textContent = t || ''; }
  function toggle(on) {
    login.hidden = on; view.hidden = !on;
    history.replaceState(null, '', location.pathname + location.search + (on ? '#talep' : ''));   // dil degisiminde sayfa yenilenir, form acik kalsin
    if (on) { if (!done.hidden) { form.reset(); show('form'); } $('arTitle').focus(); } else open.focus();
  }
  function post(op, extra) {
    var p = new URLSearchParams(new FormData(form));
    p.set('op', op); p.set('culture', window.RiverLang === 'en' ? 'en' : 'tr');
    for (var k in extra) p.set(k, extra[k]);
    return fetch('AccessRequest.ashx', { method: 'POST', body: p, credentials: 'same-origin' }).then(function (r) { return r.json(); });
  }
  function run(btn, op, extra, ok) {
    if (busy) return; busy = true; btn.disabled = true; setErr(null);
    post(op, extra).then(function (d) { if (d.ok) ok(d); else setErr(d.error || FAIL); }, function () { setErr(FAIL); })
      .then(function () { busy = false; if (btn !== $('arResend') || !timer) btn.disabled = false; });
  }
  function wait() {
    var n = 60, b = $('arResend'), w = $('arWait'); clearInterval(timer); b.disabled = true; w.textContent = '(' + n + ')';
    timer = setInterval(function () { n--; w.textContent = n > 0 ? '(' + n + ')' : ''; if (n <= 0) { clearInterval(timer); timer = null; b.disabled = false; } }, 1000);
  }
  function sent(d) {
    token = d.token; $('arTo').textContent = form.elements.email.value.trim(); $('arCode').value = '';
    show('code'); wait(); $('arCode').focus();
  }

  open.addEventListener('click', function () { toggle(true); });
  $('arBack').addEventListener('click', function () { toggle(false); });
  $('arEdit').addEventListener('click', function () { show('form'); $('arEmail').focus(); });
  form.addEventListener('submit', function (e) { e.preventDefault(); run(form.querySelector('[type=submit]'), 'code', {}, sent); });
  $('arResend').addEventListener('click', function () { run(this, 'code', {}, sent); });
  codeForm.addEventListener('submit', function (e) {
    e.preventDefault();
    run(codeForm.querySelector('[type=submit]'), 'submit', { token: token, code: $('arCode').value }, function (d) {
      token = null; show('done');
      var ps = done.querySelectorAll('[data-res]');
      for (var i = 0; i < ps.length; i++) ps[i].hidden = ps[i].getAttribute('data-res') !== d.result;
    });
  });
  if (location.hash === '#talep') toggle(true);
})();
