/* Ortak kod: sabitler, API çağrıları, yardımcılar, oturum, giriş sayfası */

/* ---------- 1) CONFIG + sabitler ---------- */
const CONFIG = {
  API_BASE: "http://localhost:5062/api"  // backend: backend/StajEvrak.Api -> "dotnet run"
};

const ROLE_STUDENT = "ROLE_STUDENT";
const ROLE_ADMIN = "ROLE_ADMIN";
const ROLE_HOME = { [ROLE_STUDENT]: "student.html", [ROLE_ADMIN]: "admin.html" };

const ALLOWED_EXT = ["doc", "docx", "pdf", "jpeg", "jpg", "png"];
const DATASET_EXT = ["csv", "xlsx"];

// Belge akışı: Yüklendi > İnceleniyor > Hatalı/Eksik > Onaylandı > Tamamlandı
const STATUSES = ["uploaded", "reviewing", "faulty", "approved", "completed"];
const STATUS_LABEL = {
  uploaded: "Yüklendi", reviewing: "İnceleniyor", faulty: "Hatalı / Eksik",
  approved: "Onaylandı", completed: "Tamamlandı"
};
const STATUS_FROM_API = {
  YUKLENDI: "uploaded", INCELENIYOR: "reviewing", HATALI_EKSIK: "faulty",
  ONAYLANDI: "approved", TAMAMLANDI: "completed"
};

// Admin'in yapabileceği statü geçişleri (backend kuralıyla aynı).
const NEXT_STATUSES = { uploaded: ["reviewing"], reviewing: ["completed", "faulty"], faulty: [], approved: [], completed: ["faulty"] };
const ACTION_LABEL = { reviewing: "İncelemeye al", completed: "Onayla (Tamamlandı)", faulty: "Hatalı / Eksik olarak işaretle" };

const GF_LABEL = { gonderildi: "Gönderildi", hata: "Hata", yok: "Yok" };

// Ek-16'daki "Sağlık yardım statüsü" seçenekleri
const SAGLIK_SECENEKLERI = [
  "Genel Sağlık sigortası kapsamındayım",
  "Anne-Baba üzerinden sağlık yardımı almaktayım",
  "Sosyal Sigortalar Kurumu'na tabi olarak çalıştığımdan kendi sağlık yardımım var",
  "Bağ-Kur'a tabi olarak çalıştığımdan kendi sağlık yardımım var",
  "Emekli Sandığı'na tabi olarak çalıştığımdan kendi sağlık yardımım var",
  "Herhangi bir sosyal güvencem olmadığından sağlık yardımı alamıyorum"
];

// Elle giriş formu (ManualFormData JSON anahtarları, sözleşme 5.1).
// Alan: [anahtar, etiket, input tipi, ipucu, seçenekler]
const FORM_SECTIONS = [
  { title: "Öğrenci bilgileri", fields: [
    ["adSoyad", "Adı soyadı", "text"], ["tcNo", "T.C. kimlik no", "text", "Yabancıysa 99 ile başlar"],
    ["uyruk", "Uyruğu", "text", "T.C. veya ülke adı"], ["ogrenciNo", "Öğrenci numarası", "text"],
    ["dogumTarihi", "Doğum tarihi", "date"], ["adres", "İkametgâh adresi", "text", "Mah., cadde/sokak, bina no, daire no, ilçe/il"],
    ["bolum", "Bölümü", "text", "Örn. Yazılım Mühendisliği"], ["email", "E-posta adresi", "email"],
    ["telefon", "Telefon no", "tel", "+90 5xx xxx xx xx"], ["eskiStajGun", "Daha önce yaptığı staj gün sayısı", "number", "Örn. 0"],
    ["saglikYardimi", "Sağlık yardım statüsü", "select", "", SAGLIK_SECENEKLERI]
  ]},
  { title: "Staj dönemi", fields: [
    ["teslimYili", "Öğretim yılı", "text", "Örn. 2025-2026"], ["yariyil", "Yarıyıl", "select", "", ["Güz", "Bahar", "Yaz"]],
    ["stajBaslangic", "Staj başlangıç tarihi", "date"], ["stajBitis", "Staj bitiş tarihi", "date"],
    ["stajGunSayisi", "Belgede yazan staj günü", "number", "Ek-16'da yazan gün sayısı"]
  ]},
  { title: "Staj yeri", fields: [
    ["isyeriAdi", "Staj yerinin adı", "text"], ["hizmetAlani", "Hizmet alanı", "text"],
    ["isyeriAdres", "Staj yeri adresi", "text"], ["isyeriWeb", "Web adresi", "text"],
    ["isyeriTelefon", "Staj yeri telefon", "tel", "+90 xxx xxx xx xx"], ["isyeriFaks", "Faks (boş olabilir)", "tel"],
    ["isyeriEmail", "Staj yeri e-posta", "email"]
  ]},
  { title: "Çalışan sayıları", fields: [
    ["calisanSayisi", "Çalışan sayısı", "number"], ["muhendisSayisi", "Mühendis sayısı", "number"]
  ]},
  { title: "Ek-16'daki Evet / Hayır soruları", fields: [
    ["yurtdisi", "Staj yurt dışında mı?", "select", "", ["E", "H"]],
    ["haftaSonuCalisiliyor", "Hafta sonu çalışılıyor mu?", "select", "", ["E", "H"]],
    ["ucretAliyor", "Ücret alıyor mu?", "select", "", ["E", "H"]]
  ]},
  { title: "İşveren / yetkili", fields: [
    ["isverenAdSoyad", "Adı soyadı", "text"], ["isverenUnvan", "Unvanı", "text"],
    ["isverenEmail", "E-posta", "email"], ["isverenTelefon", "Telefon", "tel", "+90 xxx xxx xx xx"]
  ]}
];
const ALL_FIELDS = FORM_SECTIONS.flatMap(s => s.fields).concat([["muhendisBolumu", "Mühendislerin mezuniyet bölümü"], ["stajGunleri", "Haftalık staj günleri"]]);
const fieldLabel = key => (ALL_FIELDS.find(f => f[0] === key) || [key, key])[1];

// Test veri setinin 12 sütunu
const DATASET_KEYS = ["adSoyad", "tcNo", "uyruk", "ogrenciNo", "dogumTarihi", "adres", "bolum", "teslimYili", "eskiStajGun", "email", "telefon", "saglikYardimi"];

const DAYS = [["PZT", "Pzt"], ["SAL", "Sal"], ["CAR", "Çar"], ["PER", "Per"], ["CUM", "Cum"], ["CMT", "Cmt"], ["PAZ", "Paz"]];
const GROUP_ORDER = ["Kimlik", "İletişim", "Tarih", "Staj Günü", "İmza/Onay", "Mühendis", "Boş Alan", "Diğer"];

const extOf = name => (name.split(".").pop() || "").toLowerCase();

/* ---------- 2) api: tüm sunucu çağrıları ---------- */
async function http(path, { method = "GET", body, isForm = false } = {}) {
  const headers = {};
  const token = Session.token();
  if (token) headers["Authorization"] = "Bearer " + token;
  if (body && !isForm) headers["Content-Type"] = "application/json";
  const res = await fetch(CONFIG.API_BASE + path, { method, headers, body: body ? (isForm ? body : JSON.stringify(body)) : undefined });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    // Oturum geçersizse veya rol yetmiyorsa 403 + redirectTo gelir: çıkış yapılıp login'e gidilir.
    if (res.status === 403 && data.redirectTo) {
      Session.clear();
      window.location.href = "index.html?reason=forbidden";
    }
    throw new Error(errorText(data, res.status));
  }
  return data;
}

// Backend hata yanıtı: { message, remainingAttempts?, lockedUntil?, redirectTo? }
// 400 doğrulama hatası: { errors: { Alan: ["mesaj"] } }
function errorText(data, status) {
  if (data.errors) return Object.values(data.errors).flat().join(" ");
  let text = data.message || "Sunucu hatası (" + status + ")";
  if (data.remainingAttempts != null) text += " Kalan deneme hakkı: " + data.remainingAttempts + ".";
  if (data.lockedUntil) {
    const until = new Date(data.lockedUntil).toLocaleTimeString("tr-TR", { hour: "2-digit", minute: "2-digit" });
    text += " Tekrar deneme: " + until + ".";
  }
  return text;
}

function parseJson(text) { try { return text ? JSON.parse(text) : null; } catch (e) { return null; } }

// Backend'in belge yanıtını arayüzün kullandığı yapıya çevirir.
function fromApiDoc(d) {
  const data = parseJson(d.manualFormData) || {};
  const report = parseJson(d.comparisonReport);
  const hasReport = !!d.comparisonReport;
  return {
    id: d.id, userId: d.userId, username: d.username || "",
    studentName: data.adSoyad || d.username || "", studentNo: data.ogrenciNo || "",
    fileName: d.fileName, uploadedAt: d.uploadedAt,
    status: STATUS_FROM_API[d.status] || d.status,
    data, hasManual: Object.keys(data).length > 0,
    parsed: parseJson(d.parsedData) || {}, // belgeden okunan alanlar (elle giriş formunda taslak olarak kullanılır)
    googleFormStatus: d.googleFormStatus || "", googleFormError: d.googleFormError || "",
    comparison: !hasReport && !d.isReadyForSubmission ? null : {
      ready: d.isReadyForSubmission,
      byAdmin: d.isReadyForSubmission && !hasReport, // rapor yoksa hazır olması admin onayından
      note: report ? (report.note || "") : (d.comparisonReport || ""),
      mismatches: report && Array.isArray(report.mismatches) ? report.mismatches : [],
      issues: report && Array.isArray(report.issues) ? report.issues : [],
      signatures: report && Array.isArray(report.signatures) ? report.signatures : []
    }
  };
}

function fromApiDataset(r) {
  return {
    adSoyad: r.fullName, tcNo: r.maskedTcNo, uyruk: r.nationality, ogrenciNo: r.studentNo,
    dogumTarihi: r.birthDate, adres: r.address, bolum: r.department, teslimYili: r.submissionYear,
    eskiStajGun: r.previousInternshipDays, email: r.email, telefon: r.phone, saglikYardimi: r.healthInsuranceStatus
  };
}

const api = {
  // POST /auth/login {identifier, password} -> {token, expiresAt, user:{id, username, email, role, dashboardView}}
  login({ identifier, password }) { return http("/auth/login", { method: "POST", body: { identifier, password } }); },
  // POST /auth/register {username, email, password}
  register({ username, email, password }) { return http("/auth/register", { method: "POST", body: { username, email, password } }); },
  // POST /auth/logout -> token'ı geçersiz kılar
  logout() { return http("/auth/logout", { method: "POST" }); },

  // GET /documents (öğrencinin kendi belgeleri)
  async getMyDocuments() { return (await http("/documents")).map(fromApiDoc); },

  // POST /documents/upload  veya  POST /documents/:id/reupload   (multipart: file, manualFormData isteğe bağlı)
  async uploadDocument({ file, replaceId }) {
    const fd = new FormData();
    fd.append("file", file);
    const path = replaceId ? "/documents/" + replaceId + "/reupload" : "/documents/upload";
    const res = await http(path, { method: "POST", body: fd, isForm: true });
    return { ...fromApiDoc(res.document), parse: res.parse };
  },

  // PUT /documents/:id/manualdata {manualFormData: "<JSON metin>"} -> DocumentResponse
  // Kaydeder, karşılaştırmayı ve kuralları yeniden çalıştırır. Öğrenci Tamamlandı belgede 403 alır.
  async saveManualData(id, data) {
    return fromApiDoc(await http("/documents/" + id + "/manualdata", { method: "PUT", body: { manualFormData: JSON.stringify(data) } }));
  },

  // POST /staj-gunleri/hesapla {baslangic, bitis, gunler:"PZT,SAL"} -> {gunSayisi, tatiller:[]}
  hesaplaStajGunu(baslangic, bitis, gunler) { return http("/staj-gunleri/hesapla", { method: "POST", body: { baslangic, bitis, gunler } }); },

  // GET /students/me/google-form -> {url};  PUT {url}, geçersizse 400 + {message}
  getGoogleForm() { return http("/students/me/google-form"); },
  saveGoogleForm(url) { return http("/students/me/google-form", { method: "PUT", body: { url } }); },

  // GET /documents/:id/file -> yüklenen dosya, yeni sekmede açılır
  async openDocumentFile(id, fileName) {
    const tab = window.open("", "_blank"); // tıklama anında açılır, yoksa tarayıcı engeller
    try {
      const res = await fetch(CONFIG.API_BASE + "/documents/" + id + "/file", { headers: { Authorization: "Bearer " + Session.token() } });
      if (!res.ok) {
        const data = await res.json().catch(() => ({}));
        if (res.status === 403 && data.redirectTo) { Session.clear(); window.location.href = "index.html?reason=forbidden"; }
        throw new Error(errorText(data, res.status));
      }
      const url = URL.createObjectURL(await res.blob());
      if (tab) { tab.location.href = url; return; }
      downloadUrl(url, fileName || "belge");
    } catch (err) { if (tab) tab.close(); throw err; }
  },

  // DELETE /documents/:id (öğrenci: Tamamlandı ise 403; admin: her zaman)
  deleteDocument(id) { return http("/documents/" + id, { method: "DELETE" }); },

  // GET /admin/documents (admin: tüm belgeler)
  async getAllDocuments() { return (await http("/admin/documents")).map(fromApiDoc); },

  // Statü: review / approve / mark-defective {reason}. Akışa aykırı geçişte 409.
  async updateDocumentStatus(id, status, reason) {
    const path = { reviewing: "review", completed: "approve", faulty: "mark-defective" }[status];
    if (!path) throw new Error("Bu durum değişikliği yapılamaz.");
    return fromApiDoc(await http("/admin/documents/" + id + "/" + path, { method: "POST", body: status === "faulty" ? { reason } : undefined }));
  },

  // POST /admin/documents/:id/googleform -> Google Form'a tekrar gönderir
  resendGoogleForm(id) { return http("/admin/documents/" + id + "/googleform", { method: "POST" }); },

  // POST /admin/ek17 {documentIds:[...]} -> Ek-17 .xlsx dosyası; sadece Tamamlandı belgeler, tek bölüm + tek öğretim yılı (değilse 409)
  async downloadEk17(ids) {
    const res = await fetch(CONFIG.API_BASE + "/admin/ek17", {
      method: "POST", headers: { Authorization: "Bearer " + Session.token(), "Content-Type": "application/json" },
      body: JSON.stringify({ documentIds: ids })
    });
    if (!res.ok) throw new Error(errorText(await res.json().catch(() => ({})), res.status));
    downloadUrl(URL.createObjectURL(await res.blob()), "Ek-17.xlsx");
  },

  // POST /admin/dataset/import (multipart: file) -> { added, updated, errorCount, errors:[{rowNumber, reason}] }
  uploadDataset(file) { const fd = new FormData(); fd.append("file", file); return http("/admin/dataset/import", { method: "POST", body: fd, isForm: true }); },
  // GET /admin/dataset (kimlik no maskeli)
  async getDataset() { return (await http("/admin/dataset")).map(fromApiDataset); }
};

/* ---------- 3) Ortak yardımcılar ---------- */
function esc(v) { const d = document.createElement("div"); d.textContent = v == null ? "" : String(v); return d.innerHTML; }
function fmtDateTime(iso) { return iso ? new Date(iso).toLocaleString("tr-TR") : "-"; }
function statusBadge(s) { return '<span class="badge badge-' + esc(s) + '">' + esc(STATUS_LABEL[s] || s) + "</span>"; }

function downloadUrl(url, name) {
  const a = document.createElement("a");
  a.href = url; a.download = name;
  document.body.appendChild(a); a.click(); a.remove();
}

function toast(text, type) {
  const el = document.createElement("div");
  el.className = "toast " + (type === "error" ? "is-error" : "is-success");
  el.setAttribute("role", "status");
  el.textContent = text;
  document.body.appendChild(el);
  setTimeout(() => el.remove(), 3500);
}

// Rapor ekranı: kurallardan çıkan sorunlar gruplara göre (sözleşme 5.3)
function issuesHtml(issues) {
  if (!issues || !issues.length) return "";
  const byGroup = {};
  issues.forEach(i => { const g = i.group || "Diğer"; (byGroup[g] = byGroup[g] || []).push(i); });
  const order = GROUP_ORDER.filter(g => byGroup[g]).concat(Object.keys(byGroup).filter(g => !GROUP_ORDER.includes(g)));
  return '<div class="issues">' + order.map(g =>
    '<div class="issue-group"><h4>' + esc(g) + "</h4><ul>" + byGroup[g].map(i =>
      '<li class="sev-' + esc(i.severity) + '"><span class="sev">' + (i.severity === "error" ? "Hata" : "Uyarı") + "</span> " +
      esc(i.message) + (i.suggestion ? ' <em class="sugg">' + esc(i.suggestion) + "</em>" : "") + "</li>").join("") +
    "</ul></div>").join("") + "</div>";
}

// İmza, kaşe ve onay kısımlarının durumu (Doküman 6.4): sorun olmasa da her zaman gösterilir.
const SIGN_TEXT = { var: "Var", yok: "Yok", bos: "Boş", dolu: "Dolu", belirsiz: "Belirlenemedi" };
function signaturesHtml(list) {
  if (!list || !list.length) return "";
  const ok = s => s.state === (s.key.endsWith("Onay") ? "bos" : "var");
  return '<div class="signs"><h4>İmza, kaşe ve onay kontrolü</h4><ul>' + list.map(s => {
    const cls = s.state === "belirsiz" ? "is-unknown" : (ok(s) ? "is-ok" : "is-bad");
    return '<li class="' + cls + '"><span>' + esc(s.label) + "</span> <strong>" + esc(SIGN_TEXT[s.state] || s.state) + "</strong></li>";
  }).join("") + "</ul></div>";
}

// Karşılaştırma sonucu: teslime hazır mı, uyuşmayanlar ve kural sorunları
function cmpHtml(c) {
  if (!c) return "";
  const note = c.note ? '<p class="note">' + esc(c.note) + "</p>" : "";
  let html = c.ready
    ? '<p class="ready">' + (c.byAdmin ? "Teslime hazır: belge admin tarafından onaylandı." : "Teslime hazır: girilen bilgiler belgeyle ve veri setiyle uyuşuyor.") + "</p>" + note
    : '<p class="not-ready">Teslime hazır değil.</p>' + note;
  if (c.mismatches && c.mismatches.length) {
    html += '<div class="table-wrap"><table class="cmp"><thead><tr><th>Alan</th><th>Girilen</th><th>Bulunan</th><th>Kaynak</th></tr></thead><tbody>' +
      c.mismatches.map(m => "<tr><td>" + esc(m.label || fieldLabel(m.field)) + "</td><td>" + esc(m.entered) + "</td><td>" +
        esc(m.found) + "</td><td>" + esc(m.source === "belge" ? "Belge" : "Veri seti") + "</td></tr>").join("") + "</tbody></table></div>";
  }
  return html + signaturesHtml(c.signatures) + issuesHtml(c.issues);
}

/* ---------- 4) Session ---------- */
const Session = {
  save({ token, user }) { sessionStorage.setItem("staj_session", JSON.stringify({ token, user })); },
  get() { try { return JSON.parse(sessionStorage.getItem("staj_session")); } catch (e) { return null; } },
  token() { const s = this.get(); return s ? s.token : null; },
  user() { const s = this.get(); return s ? s.user : null; },
  clear() { sessionStorage.removeItem("staj_session"); },
  // Rol uymazsa oturum kapatılıp login'e yönlendirilir.
  require(role) {
    const u = this.user();
    if (!u) { window.location.href = "index.html"; return null; }
    if (u.role !== role) { this.clear(); window.location.href = "index.html?reason=forbidden"; return null; }
    return u;
  },
  async logout() {
    try { await api.logout(); } catch (e) { /* token zaten geçersiz olabilir */ }
    this.clear();
    window.location.href = "index.html";
  }
};

/* ---------- 5) Giriş / Kayıt sayfası ---------- */
(function initAuthPage() {
  const form = document.getElementById("auth-form");
  if (!form) return;
  const existing = Session.user();
  if (existing) { window.location.href = ROLE_HOME[existing.role]; return; }

  const title = document.getElementById("form-title");
  const btn = document.getElementById("submit-btn");
  const msg = document.getElementById("form-message");
  const tabs = document.querySelectorAll(".tab");
  let mode = "login";

  function show(text, type) {
    msg.textContent = text;
    msg.className = "message " + (type === "success" ? "is-success" : "is-error");
    msg.hidden = !text;
  }

  // data-only="login" | "register": alan sadece o modda görünür.
  function refresh() {
    const reg = mode === "register";
    form.querySelectorAll("[data-only]").forEach(el => { el.hidden = el.dataset.only !== mode; });
    title.textContent = reg ? "Öğrenci hesabı oluştur" : "Hesabına giriş yap";
    btn.textContent = reg ? "Kayıt ol" : "Giriş yap";
    form.elements.password.autocomplete = reg ? "new-password" : "current-password";
    tabs.forEach(t => { const on = t.dataset.mode === mode; t.classList.toggle("is-active", on); t.setAttribute("aria-selected", on); });
  }

  tabs.forEach(t => t.addEventListener("click", () => { mode = t.dataset.mode; refresh(); show(""); }));
  if (new URLSearchParams(location.search).get("reason") === "forbidden") {
    show("Bu sayfaya erişim yetkin yok (403). Lütfen giriş yap.", "error");
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const v = {
      identifier: form.elements.identifier.value.trim(),
      username: form.elements.username.value.trim(),
      email: form.elements.email.value.trim(),
      password: form.elements.password.value, password2: form.elements.password2.value
    };
    // Kurallar backend ile aynı
    if (mode === "login") {
      if (!v.identifier) return show("Kullanıcı adı veya e-posta gir.", "error");
      if (!v.password) return show("Şifreni gir.", "error");
    } else {
      if (v.username.length < 3 || v.username.length > 100) return show("Kullanıcı adı 3-100 karakter olmalı.", "error");
      if (!/^\S+@\S+\.\S+$/.test(v.email)) return show("Geçerli bir e-posta gir.", "error");
      if (v.password.length < 6) return show("Şifre en az 6 karakter olmalı.", "error");
      if (v.password !== v.password2) return show("Şifreler aynı değil.", "error");
    }
    btn.disabled = true; show("");
    try {
      if (mode === "login") {
        const session = await api.login(v);
        Session.save(session);
        window.location.href = ROLE_HOME[session.user.role];
      } else {
        await api.register(v);
        mode = "login"; refresh();
        form.elements.identifier.value = v.username;
        form.elements.password.value = ""; form.elements.password2.value = "";
        show("Kayıt başarılı. Şimdi giriş yapabilirsin.", "success");
      }
    } catch (err) {
      show(err.message, "error");
    } finally {
      btn.disabled = false;
    }
  });

  refresh();
})();
