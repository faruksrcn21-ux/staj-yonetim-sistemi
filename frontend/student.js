/* Öğrenci ekranı (student.html) */
(function () {
  const user = Session.require(ROLE_STUDENT);
  if (!user) return;

  const $ = id => document.getElementById(id);
  const list = $("doc-list"), empty = $("empty");
  let replaceId = null, currentDoc = null;

  $("user-name").textContent = user.username;
  $("logout-btn").addEventListener("click", () => Session.logout());

  function note(el, text) { el.textContent = text; el.className = "message is-error"; el.hidden = !text; }

  /* ---------- Google Form adresi ---------- */
  api.getGoogleForm().then(r => { $("gf-url").value = r.url || ""; }).catch(() => {});
  $("gf-save").addEventListener("click", async () => {
    try { await api.saveGoogleForm($("gf-url").value.trim()); toast("Google Form adresi kaydedildi."); }
    catch (err) { $("gf-popup-text").textContent = err.message; $("gf-popup").showModal(); } // geçersiz adres: pop-up
  });
  $("gf-popup-close").addEventListener("click", () => $("gf-popup").close());

  /* ---------- Belge listesi ---------- */
  function gfLine(d) {
    if (d.status !== "completed" || !d.googleFormStatus) return "";
    const t = { gonderildi: "Google Form'a gönderildi.", hata: "Google Form'a gönderilemedi: " + d.googleFormError, yok: "Google Form adresi girilmediği için gönderilmedi." }[d.googleFormStatus] || "";
    return t ? '<p class="note">' + esc(t) + "</p>" : "";
  }

  function render(docs) {
    empty.hidden = docs.length > 0;
    list.innerHTML = docs.slice().reverse().map(d => {
      const actions = d.status === "completed"
        ? '<p class="note">Bu belge tamamlandı, değiştirilemez ve silinemez.</p>'
        : '<div class="row-actions"><button type="button" class="btn btn-solid" data-act="info" data-id="' + d.id + '">Bilgilerimi gir / düzenle</button>' +
          '<button type="button" class="btn" data-act="redo" data-id="' + d.id + '">Dosyayı yeniden yükle</button>' +
          '<button type="button" class="btn" data-act="del" data-id="' + d.id + '">Sil</button></div>';
      return '<li class="app-item"><header><h3>' + esc(d.fileName) + "</h3>" + statusBadge(d.status) + "</header>" +
        '<div class="muted">Yüklenme: ' + fmtDateTime(d.uploadedAt) + "</div>" + cmpHtml(d.comparison) + gfLine(d) + actions + "</li>";
    }).join("");
  }

  // Belge arka planda analiz edilir; "Yüklendi" durumunda belge varken liste 3 saniyede bir yenilenir.
  let docs = [], refreshTimer = null;
  async function load() {
    clearTimeout(refreshTimer);
    try {
      docs = await api.getMyDocuments();
      render(docs);
      if (docs.some(d => d.status === "uploaded")) refreshTimer = setTimeout(load, 3000);
    } catch (err) { toast(err.message, "error"); }
  }

  list.addEventListener("click", async (e) => {
    const b = e.target.closest("button[data-act]");
    if (!b) return;
    const doc = docs.find(d => d.id === Number(b.dataset.id));
    if (!doc) return;
    if (b.dataset.act === "info") return openManual(doc);
    if (b.dataset.act === "redo") return openUpload(doc.id);
    if (!confirm("Bu belgeyi silmek istediğine emin misin?")) return;
    try { await api.deleteDocument(doc.id); toast("Belge silindi."); load(); } catch (err) { toast(err.message, "error"); }
  });

  /* ---------- Dosya yükleme (sadece dosya) ---------- */
  const upDlg = $("upload-dialog");
  function openUpload(id) {
    replaceId = id || null;
    $("upload-form").reset(); note($("up-message"), "");
    $("up-title").textContent = id ? "Dosyayı yeniden yükle" : "Evrak yükle";
    upDlg.showModal();
  }
  $("upload-btn").addEventListener("click", () => openUpload(null));
  $("up-cancel").addEventListener("click", () => upDlg.close());

  $("upload-form").addEventListener("submit", async (e) => {
    e.preventDefault();
    const file = $("file").files[0];
    if (!file) return note($("up-message"), "Bir belge seç.");
    if (!ALLOWED_EXT.includes(extOf(file.name))) {
      $("file").value = "";
      return note($("up-message"), "Desteklenmeyen format. Sadece .doc, .docx, .pdf, .jpeg ve .png yükleyebilirsin.");
    }
    note($("up-message"), ""); $("up-submit").disabled = true; $("up-submit").textContent = "Yükleniyor...";
    try {
      const doc = await api.uploadDocument({ file, replaceId });
      upDlg.close();
      let text = "Evrak yüklendi, inceleniyor. Şimdi \"Bilgilerimi gir\" ile bilgilerini ekle.";
      if (doc.parse && !doc.parse.isReadable && doc.parse.reason) text += " Not: " + doc.parse.reason;
      toast(text);
      load();
    } catch (err) { note($("up-message"), err.message); }
    finally { $("up-submit").disabled = false; $("up-submit").textContent = "Yükle"; }
  });

  /* ---------- Elle giriş formu ---------- */
  const manDlg = $("manual-dialog");

  function input(k, type, hint, options) {
    if (type === "select")
      return '<select id="f_' + k + '" name="' + k + '"><option value="">Seçiniz</option>' +
        options.map((s, i) => '<option value="' + esc(s) + '">' + (k === "saglikYardimi" ? (i + 1) + "- " : "") + esc(s) + "</option>").join("") + "</select>";
    return '<input id="f_' + k + '" name="' + k + '" type="' + type + '"' + (hint ? ' placeholder="' + esc(hint) + '"' : "") + ">";
  }
  function field([k, label, type, hint, options]) {
    return '<div class="field"><label for="f_' + k + '">' + esc(label) + "</label>" + input(k, type, hint, options) + "</div>";
  }

  // Bölümler; "Staj dönemi" altına gün seçimi, "Çalışan sayıları" altına mühendis uyarı kutusu eklenir.
  const dayBox = '<div class="field"><label>Haftalık staj günleri</label><div class="day-checks">' +
    DAYS.map(([c, n]) => '<label class="chk"><input type="checkbox" name="gun" value="' + c + '"> ' + n + "</label>").join("") +
    '</div><p id="gun-sonuc" class="hint"></p></div>';
  const engBox = '<div id="eng-box" class="eng-box" hidden><strong>Mühendis sayısı 5\'ten az.</strong> ' +
    'Mühendislerin hangi bölümden mezun olduğunu yaz.<div class="field"><label for="f_muhendisBolumu">Mühendislerin mezuniyet bölümü</label>' +
    '<input id="f_muhendisBolumu" name="muhendisBolumu" type="text"></div></div>';

  $("manual-fields").innerHTML = FORM_SECTIONS.map(s =>
    '<h3 class="sec-title">' + esc(s.title) + '</h3><div class="grid2">' + s.fields.map(field).join("") + "</div>" +
    (s.title === "Staj dönemi" ? dayBox : "") + (s.title === "Çalışan sayıları" ? engBox : "")
  ).join("");

  function updateEng() {
    const n = parseInt($("f_muhendisSayisi").value, 10);
    $("eng-box").hidden = !(n >= 0 && n < 5);
  }
  $("f_muhendisSayisi").addEventListener("input", updateEng);

  // Staj günü seçimi: tarih ve gün değişince gün sayısı sunucudan hesaplanır
  const checkedDays = () => Array.from(document.querySelectorAll('input[name="gun"]:checked')).map(c => c.value);
  let calcTimer = null;
  function calcDays() {
    clearTimeout(calcTimer);
    calcTimer = setTimeout(async () => {
      const b = $("f_stajBaslangic").value, e = $("f_stajBitis").value, g = checkedDays().join(",");
      const out = $("gun-sonuc");
      if (!b || !e || !g) { out.textContent = ""; return; }
      if (e <= b) { out.textContent = "Bitiş tarihi başlangıçtan sonra olmalı."; return; }
      try {
        const r = await api.hesaplaStajGunu(b, e, g);
        out.textContent = "Hesaplanan staj günü: " + r.gunSayisi + (r.tatiller && r.tatiller.length ? " (resmi tatiller: " + r.tatiller.join(", ") + ")" : "");
      } catch (err) { out.textContent = "Gün sayısı hesaplanamadı: " + err.message; }
    }, 400);
  }
  ["f_stajBaslangic", "f_stajBitis"].forEach(id => $(id).addEventListener("change", calcDays));
  document.querySelectorAll('input[name="gun"]').forEach(c => c.addEventListener("change", calcDays));

  // Belgeden okunan değerleri form biçimine çevirir: "01.02.2003" -> "2003-02-01" (tarih kutusu),
  // "2026-2027 Yaz" -> öğretim yılı "2026-2027" + yarıyıl "Yaz". Seçenekte olmayan değer boş kalır.
  function draftFromParsed(parsed) {
    const draft = {};
    Object.entries(parsed || {}).forEach(([k, v]) => {
      v = String(v || "").trim();
      if (!v) return;
      const el = $("f_" + k);
      if (!el) return;
      if (el.type === "date") {
        const m = v.match(/^(\d{1,2})[./-](\d{1,2})[./-](\d{4})$/);
        if (m) draft[k] = m[3] + "-" + m[2].padStart(2, "0") + "-" + m[1].padStart(2, "0");
        return;
      }
      if (k === "teslimYili") {
        const m = v.match(/(\d{4})\s*-\s*(\d{4})\s*(G[üu]z|Bahar|Yaz)?/i);
        if (m) {
          draft.teslimYili = m[1] + "-" + m[2];
          if (m[3]) draft.yariyil = ["Güz", "Bahar", "Yaz"].find(s => s.toLowerCase().replace("ü", "u") === m[3].toLowerCase().replace("ü", "u"));
        }
        return;
      }
      if (el.tagName === "SELECT") {
        const opt = Array.from(el.options).find(o => o.value && o.value.toLocaleLowerCase("tr") === v.toLocaleLowerCase("tr"));
        if (opt) draft[k] = opt.value;
        return;
      }
      draft[k] = v;
    });
    return draft;
  }
  // Öğrenci taslak alanı değiştirince sarı işaret kalkar
  $("manual-fields").addEventListener("input", e => e.target.classList.remove("is-draft"));
  $("manual-fields").addEventListener("change", e => e.target.classList.remove("is-draft"));

  function openManual(doc) {
    currentDoc = doc; note($("man-message"), "");
    $("manual-form").reset();
    // Bu belgeye bilgi girildiyse form o bilgilerle açılır. Girilmediyse belgeden okunan değerler
    // taslak olarak gelir; öğrenci kontrol edip düzeltir, "Kaydet"e basmadan hiçbir şey kaydedilmez.
    const draft = doc.hasManual ? {} : draftFromParsed(doc.parsed);
    const base = Object.assign({}, draft, { email: user.email }, doc.data);
    ALL_FIELDS.forEach(([k]) => {
      const el = $("f_" + k); if (!el) return;
      el.value = base[k] || "";
      el.classList.toggle("is-draft", !!draft[k] && el.value !== "" && el.value === draft[k]);
    });
    const draftCount = document.querySelectorAll("#manual-fields .is-draft").length;
    $("man-draft").hidden = !draftCount;
    $("man-draft").textContent = draftCount
      ? draftCount + " alan belgeden okunan değerlerle taslak olarak dolduruldu (sarı alanlar). " +
        "Okuma hatalı olabilir: her alanı belgenle karşılaştır, yanlışları düzelt, sonra kaydet."
      : "";
    const days = (base.stajGunleri || "").split(",");
    document.querySelectorAll('input[name="gun"]').forEach(c => { c.checked = days.includes(c.value); });
    updateEng(); calcDays();
    manDlg.showModal();
  }
  $("man-cancel").addEventListener("click", () => manDlg.close());

  $("manual-form").addEventListener("submit", async (e) => {
    e.preventDefault();
    const data = {};
    ALL_FIELDS.forEach(([k]) => { const el = $("f_" + k); if (el) data[k] = el.value.trim(); });
    data.stajGunleri = checkedDays().join(",");
    const n = parseInt(data.muhendisSayisi, 10);
    if (!(n >= 0 && n < 5)) data.muhendisBolumu = ""; // bölüm sadece mühendis < 5 ise sorulur
    if (data.stajBaslangic && data.stajBitis && data.stajBitis <= data.stajBaslangic)
      return note($("man-message"), "Staj bitiş tarihi, başlangıç tarihinden sonra olmalı.");

    note($("man-message"), ""); $("man-submit").disabled = true; $("man-submit").textContent = "Kaydediliyor...";
    try {
      const doc = await api.saveManualData(currentDoc.id, data);
      manDlg.close();
      toast(doc.comparison && doc.comparison.ready ? "Bilgiler kaydedildi, belge teslime hazır." : "Bilgiler kaydedildi. Raporda düzeltilecek yerler var.");
      load();
    } catch (err) { note($("man-message"), err.message); }
    finally { $("man-submit").disabled = false; $("man-submit").textContent = "Kaydet ve kontrol et"; }
  });

  load();
})();
