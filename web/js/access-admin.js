/* Vendor ana sayfasi · Kullanici Talepleri: onay (tip, firma, rol) ve ret (sebep). Yetki ve kurallar sunucuda (AccessDecision.ashx). */
(function () {
  var box = document.getElementById('sec-access'); if (!box) return;
  var CO = window.ACCESS_COMPANIES || {};
  var ROLES = {
    Partner: [['PartnerAdmin', 'Bayi Yöneticisi'], ['PartnerUser', 'Bayi Kullanıcısı']],
    Customer: [['CustomerAdmin', 'Müşteri Yöneticisi'], ['CustomerUser', 'Müşteri Kullanıcısı']]
  };
  var MSG = {
    approve: ['Kullanıcı oluşturuldu. Giriş bilgileri e-posta ile gönderildi.', 'Kullanıcı oluşturuldu ancak e-posta gönderilemedi. Kullanıcılar sayfasındaki Şifre düğmesiyle yeni şifre gönderin.'],
    reject: ['Talep reddedildi. Sebep e-posta ile bildirildi.', 'Talep reddedildi ancak e-posta gönderilemedi. Sebebi talep edene ayrıca iletin.']
  };
  var FAIL = 'İşlem tamamlanamadı. Lütfen birkaç dakika sonra tekrar deneyin.';
  function T(s) { return window.RiverT ? window.RiverT(s) : s; }
  function fill(sel, first, rows) {
    sel.textContent = '';
    [['', T(first)]].concat(rows).forEach(function (r) { var o = document.createElement('option'); o.value = r[0]; o.textContent = r[1]; sel.appendChild(o); });
  }
  function types(form) {
    var t = form.elements.type.value, has = !!ROLES[t], co = form.elements.company, ro = form.elements.role;
    fill(co, has ? 'Firma seçin' : 'Önce kullanıcı tipini seçin', has ? (CO[t] || []).map(function (c) { return [c.id, c.name]; }) : []);
    fill(ro, has ? 'Rol seçin' : 'Önce kullanıcı tipini seçin', has ? ROLES[t].map(function (r) { return [r[0], T(r[1])]; }) : []);
    co.disabled = ro.disabled = !has;
  }
  [].forEach.call(box.querySelectorAll('form[data-op=approve]'), types);

  box.addEventListener('change', function (e) { if (e.target.name === 'type') types(e.target.form); });
  box.addEventListener('click', function (e) {
    var b = e.target.closest('[data-ac]'); if (!b) return;
    var item = b.closest('.ac-item'), op = b.getAttribute('data-ac');
    [].forEach.call(item.querySelectorAll('.ac-panel'), function (p) {
      var on = p.getAttribute('data-op') === op && p.hidden; p.hidden = !on;
      item.querySelector('[data-ac=' + p.getAttribute('data-op') + ']').setAttribute('aria-expanded', on ? 'true' : 'false');
      if (on) p.querySelector('select,textarea').focus();
    });
  });
  box.addEventListener('submit', function (e) {
    e.preventDefault();
    var f = e.target, op = f.getAttribute('data-op'), item = f.closest('.ac-item'), btn = f.querySelector('[type=submit]'), er = f.querySelector('.ac-err');
    if (btn.disabled) return;
    var p = new URLSearchParams(new FormData(f)); p.set('op', op); p.set('id', item.getAttribute('data-id'));
    var fail = function (t) { er.textContent = t || FAIL; er.hidden = false; btn.disabled = false; };
    btn.disabled = true; er.hidden = true;
    fetch('AccessDecision.ashx', { method: 'POST', body: p, credentials: 'same-origin' }).then(function (r) { return r.json(); }).then(function (d) {
      if (!d.ok) { fail(d.error); return; }
      var info = item.querySelector('.cn'), m = document.createElement('div');
      m.className = 'ac-result' + (d.mailed ? '' : ' warn'); m.setAttribute('role', 'status'); m.textContent = MSG[op][d.mailed ? 0 : 1];
      item.textContent = ''; item.appendChild(info); item.appendChild(m); item.classList.remove('ac-item');
      var n = box.querySelectorAll('.ac-item').length, c = document.getElementById('acCount'); c.textContent = n; c.hidden = n === 0;
    }).catch(function () { fail(); });
  });
})();
