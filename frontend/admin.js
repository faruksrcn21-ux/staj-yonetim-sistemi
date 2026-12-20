/* Admin ekranı (admin.html) */
(function () {
  const user = Session.require(ROLE_ADMIN);
  if (!user) return;

  const $ = id => document.getElementById(id);
  const dlg = $("review-dialog"), dlgMsg = $("dlg-message"), statusSel = $("status-select");
  let docs = [], current = null;

  $("user-name").textContent = user.username;
  $("logout-btn").addEventListener("click", () => Session.logout());

  /* ---- Sekmeler ---- */
  document.querySelectorAll(".tab[data-tab]").forEach(t => t.addEventListener("click", () => {
    document.querySelectorAll(".tab[data-tab]").forEach(x => x.classList.toggle("is-active", x === t));
    document.querySelectorAll(".tab-section").forEach(s => { s.hidden = s.id !== "tab-" + t.dataset.tab; });
    $("filters").hidden = t.dataset.tab === "data"; // filtreler sadece belge sekmelerinde
  }));

  /* ---- Filtreler (tarayıcıda) ---- */
  $("f-status").innerHTML += STATUSES.map(s => '<option value="' + s + '">' + esc(STATUS_LABEL[s]) + "</option>").join("");

  function fillOptions(sel, values, keep) {
    const first = sel.options[0].outerHTML;
    sel.innerHTML = first + values.map(v => '<option value="' + esc(v) + '">' + esc(v) + "</option>").join("");
    sel.value = values.includes(keep) ? keep : "";
  }
  const uniq = key => Array.from(new Set(docs.map(d => (d.data || {})[key]).filter(Boolean))).sort((a, b) => a.localeCompare(b, "tr"));

  function filtered() {
    const q = $("f-search").value.trim().toLocaleLowerCase("tr");
    const st = $("f-status").value, dept = $("f-dept").value, yr = $("f-year").value, rd = $("f-ready").value;
    return docs.filter(d => {
      if (st && d.status !== st) return false;
      if (dept && d.data.bolum !== dept) return false;
      if (yr && d.data.teslimYili !== yr) return false;
      const ready = !!(d.comparison && d.comparison.ready);
      if (rd === "yes" && !ready) return false;
      if (rd === "no" && ready) return false;
      return !q || (d.studentName + " " + d.studentNo + " " + d.username).toLocaleLowerCase("tr").includes(q);
    });
  }
  ["f-search", "f-status", "f-dept", "f-year", "f-ready"].forEach(id => $(id).addEventListener("input", renderDocs));

  /* ---- Belge tabloları ---- */
  const gfText = d => d.status !== "completed" ? "-" : (GF_LABEL[d.googleFormStatus] || "-");
  const readyText = d => (d.comparison && d.comparison.ready ? "Evet" : "Hayır");

  function row(d, withCheck) {
    return "<tr>" + (withCheck ? '<td><input type="checkbox" class="ek17-chk" data-id="' + d.id + '" aria-label="Ek-17 için seç"></td>' : "") +
      "<td>" + esc(d.studentName) + "</td><td>" + esc(d.studentNo) + "</td><td>" + esc(d.data.bolum) + '</td><td class="file-cell">' + esc(d.fileName) + "</td><td>" +
      fmtDateTime(d.uploadedAt) + "</td><td>" + statusBadge(d.status) + "</td><td>" + readyText(d) + "</td><td>" + esc(gfText(d)) +
      '</td><td><button type="button" class="btn" data-id="' + d.id + '">İncele</button></td></tr>';
  }

  function renderDocs() {
    const list = filtered();
    const fill = (id, items, cols, check) => {
      $(id).innerHTML = items.length ? items.map(d => row(d, check)).join("") : '<tr><td colspan="' + cols + '" class="empty">Belge yok.</td></tr>';
    };
    fill("rows-open", list.filter(d => d.status !== "completed"), 9, false);
    fill("rows-done", list.filter(d => d.status === "completed"), 10, true);
  }

  // Belgeler arka planda analiz edilir; "Yüklendi" durumunda belge varken liste 3 saniyede bir yenilenir.
  let refreshTimer = null;
  async function loadDocs() {
    clearTimeout(refreshTimer);
    try {
      docs = await api.getAllDocuments();
      fillOptions($("f-dept"), uniq("bolum"), $("f-dept").value);
      fillOptions($("f-year"), uniq("teslimYili"), $("f-year").value);
      renderDocs();
      if (docs.some(d => d.status === "uploaded")) refreshTimer = setTimeout(loadDocs, 3000);
    } catch (err) { toast(err.message, "error"); }
  }

  ["rows-open", "rows-done"].forEach(id => $(id).addEventListener("click", (e) => {
    const b = e.target.closest("button[data-id]");
    if (b) openReview(docs.find(d => String(d.id) === b.dataset.id));
  }));

  /* ---- Listeyi CSV indir (Excel'de açılır) ---- */
  $("csv-btn").addEventListener("click", () => {
    const head = ["Öğrenci", "Öğrenci no", "Bölüm", "Öğretim yılı", "Dosya", "Yüklenme", "Durum", "Teslime hazır", "Uyuşmazlık", "Hata", "Uyarı", "Google Form"];
    const cell = v => '"' + String(v == null ? "" : v).replace(/"/g, '""') + '"';
    const lines = filtered().map(d => {
      const c = d.comparison || { mismatches: [], issues: [] };
      return [d.studentName, d.studentNo, d.data.bolum, d.data.teslimYili, d.fileName, fmtDateTime(d.uploadedAt), STATUS_LABEL[d.status],
        readyText(d), c.mismatches.length, c.issues.filter(i => i.severity === "error").length, c.issues.filter(i => i.severity !== "error").length, gfText(d)].map(cell).join(";");
    });
    const blob = new Blob(["\ufeff" + [head.map(cell).join(";")].concat(lines).join("\r\n")], { type: "text/csv;charset=utf-8" });
    downloadUrl(URL.createObjectURL(blob), "belgeler.csv");
  });

  /* ---- Ek-17 ---- */
  $("ek17-btn").addEventListener("click", async () => {
    const ids = Array.from(document.querySelectorAll(".ek17-chk:checked")).map(c => Number(c.dataset.id));
    if (!ids.length) return toast("Tamamlananlar sekmesinde en az bir belge işaretle.", "error");
    try { await api.downloadEk17(ids); toast("Ek-17 indirildi."); } catch (err) { toast(err.message, "error"); }
  });

  /* ---- İnceleme penceresi: rapor, durum, Google Form, sil ---- */
  function showDlgMessage(text) { dlgMsg.textContent = text; dlgMsg.className = "message is-error"; dlgMsg.hidden = !text; }

  function openReview(d) {
    if (!d) return;
    current = d;
    const filled = ALL_FIELDS.filter(([k]) => (d.data || {})[k]);
    $("dlg-info").innerHTML = "<dt>Öğrenci</dt><dd>" + esc(d.studentName) + "</dd><dt>Dosya</dt><dd>" + esc(d.fileName) + "</dd>" +
      (filled.length ? filled.map(([k, label]) => "<dt>" + esc(label) + "</dt><dd>" + esc(d.data[k]) + "</dd>").join("") : "<dt>Elle girilen bilgi</dt><dd>Henüz girilmedi</dd>");
    $("dlg-cmp").innerHTML = cmpHtml(d.comparison);

    const gf = $("dlg-gf");
    gf.hidden = d.status !== "completed";
    gf.textContent = "Google Form: " + (GF_LABEL[d.googleFormStatus] || "gönderim yok") + (d.googleFormError ? " (" + d.googleFormError + ")" : "");
    $("dlg-gfsend").hidden = d.status !== "completed";

    // Sadece akışa uygun işlemler listelenir.
    const next = NEXT_STATUSES[d.status] || [];
    statusSel.innerHTML = '<option value="">Şu an: ' + esc(STATUS_LABEL[d.status] || d.status) + "</option>" +
      next.map(s => '<option value="' + s + '">' + esc(ACTION_LABEL[s]) + "</option>").join("");
    statusSel.disabled = next.length === 0;
    $("dlg-save").disabled = next.length === 0;
    showDlgMessage(next.length ? "" : (d.status === "faulty" ? "Öğrencinin belgeyi düzeltip yeniden yüklemesi bekleniyor." : "Bu belgede durum değişikliği yapılamaz."));
    if (!next.length) dlgMsg.className = "message";
    dlg.showModal();
  }

  $("dlg-close").addEventListener("click", () => dlg.close());
  $("dlg-file").addEventListener("click", async () => {
    try { await api.openDocumentFile(current.id, current.fileName); } catch (err) { showDlgMessage(err.message); }
  });
  $("dlg-gfsend").addEventListener("click", async () => {
    try { await api.resendGoogleForm(current.id); dlg.close(); toast("Google Form'a gönderildi."); loadDocs(); } catch (err) { showDlgMessage(err.message); }
  });

  $("dlg-save").addEventListener("click", async () => {
    const status = statusSel.value;
    if (!status) return showDlgMessage("Bir işlem seç.");
    let reason;
    if (status === "faulty") {
      reason = prompt("Hatalı / Eksik sebebi (öğrenci bu notu görecek):");
      if (reason === null) return; // vazgeçti
    }
    try {
      await api.updateDocumentStatus(current.id, status, reason);
      dlg.close(); toast("Durum güncellendi."); loadDocs();
    } catch (err) { showDlgMessage(err.message); }
  });

  $("dlg-delete").addEventListener("click", async () => {
    if (!confirm("Bu belge kalıcı olarak silinecek. Emin misin?")) return;
    try { await api.deleteDocument(current.id); dlg.close(); toast("Belge silindi."); loadDocs(); } catch (err) { showDlgMessage(err.message); }
  });

  /* ---- Test veri seti ---- */
  $("data-head").innerHTML = "<tr>" + DATASET_KEYS.map(k => "<th>" + esc(fieldLabel(k)) + "</th>").join("") + "</tr>";

  async function loadDataset() {
    try {
      const rows = await api.getDataset();
      $("data-rows").innerHTML = rows.length
        ? rows.map(r => "<tr>" + DATASET_KEYS.map(k => "<td>" + esc(r[k]) + "</td>").join("") + "</tr>").join("")
        : '<tr><td colspan="12" class="empty">Veri seti yüklenmedi.</td></tr>';
    } catch (err) { toast(err.message, "error"); }
  }

  $("dataset-btn").addEventListener("click", async () => {
    const file = $("dataset-file").files[0];
    if (!file) return toast("Bir dosya seç.", "error");
    if (!DATASET_EXT.includes(extOf(file.name))) return toast("Sadece CSV veya Excel (.xlsx) yükleyebilirsin.", "error");
    try {
      const res = await api.uploadDataset(file);
      toast(res.added + " kayıt eklendi, " + res.updated + " kayıt güncellendi.");
      if (res.errorCount) {
        const list = res.errors.slice(0, 5).map(e => "Satır " + e.rowNumber + ": " + e.reason).join(" ");
        toast(res.errorCount + " satır alınmadı. " + list + (res.errorCount > 5 ? " ..." : ""), "error");
      }
      loadDataset();
    } catch (err) { toast(err.message, "error"); }
  });

  loadDocs();
  loadDataset();
})();
