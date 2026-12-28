(function () {
  'use strict';

  const DB_NAME = 'b1n-everyday-db';
  const DB_VERSION = 1;
  const STORE_KV = 'kv';
  const AUTO_LOCK_MS = 5 * 60 * 1000;
  const CLIPBOARD_CLEAR_SEC = 20;

  // ---------- IndexedDB helper ----------
  let dbPromise = null;
  function openDB() {
    if (dbPromise) return dbPromise;
    dbPromise = new Promise((resolve, reject) => {
      if (!window.indexedDB) {
        reject(new Error('IndexedDB không được hỗ trợ.'));
        return;
      }
      const req = indexedDB.open(DB_NAME, DB_VERSION);
      req.onupgradeneeded = () => {
        const db = req.result;
        if (!db.objectStoreNames.contains(STORE_KV)) db.createObjectStore(STORE_KV);
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    });
    return dbPromise;
  }

  async function kvGet(key, fallback = null) {
    try {
      const db = await openDB();
      return await new Promise((resolve) => {
        const tx = db.transaction(STORE_KV, 'readonly');
        const req = tx.objectStore(STORE_KV).get(key);
        req.onsuccess = () => resolve(req.result === undefined ? fallback : req.result);
        req.onerror = () => resolve(fallback);
      });
    } catch {
      try {
        const raw = localStorage.getItem('b1n_' + key);
        return raw ? JSON.parse(raw) : fallback;
      } catch {
        return fallback;
      }
    }
  }

  async function kvSet(key, val) {
    try {
      const db = await openDB();
      await new Promise((resolve, reject) => {
        const tx = db.transaction(STORE_KV, 'readwrite');
        const req = tx.objectStore(STORE_KV).put(val, key);
        req.onsuccess = () => resolve();
        req.onerror = () => reject(req.error);
      });
    } catch {
      try {
        if (val instanceof Uint8Array) {
          localStorage.setItem('b1n_' + key, JSON.stringify(VaultCrypto.uint8ToBase64(val)));
        } else {
          localStorage.setItem('b1n_' + key, JSON.stringify(val));
        }
      } catch { }
    }
  }

  async function kvDel(key) {
    try {
      const db = await openDB();
      await new Promise((resolve) => {
        const tx = db.transaction(STORE_KV, 'readwrite');
        const req = tx.objectStore(STORE_KV).delete(key);
        req.onsuccess = () => resolve();
        req.onerror = () => resolve();
      });
    } catch {
      try { localStorage.removeItem('b1n_' + key); } catch { }
    }
  }

  // ---------- Utility ----------
  function $(id) { return document.getElementById(id); }

  function uid() {
    if (crypto.randomUUID) return crypto.randomUUID().replace(/-/g, '').slice(0, 12);
    return Math.random().toString(36).slice(2, 10) + Date.now().toString(36).slice(-4);
  }

  function nowIsoLocal() {
    const d = new Date();
    const p = (n) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}`;
  }

  function todayKey(offsetDays = 0) {
    const d = new Date();
    d.setHours(0, 0, 0, 0);
    d.setDate(d.getDate() + offsetDays);
    const p = (n) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
  }

  function maskText(text) {
    if (!text) return '';
    if (text.length <= 2) return '•'.repeat(text.length);
    if (text.includes('@')) {
      const [u, dom] = text.split('@');
      const head = u.slice(0, Math.min(2, u.length));
      return head + '•••@' + dom;
    }
    return text.slice(0, 2) + '••••' + text.slice(-1);
  }

  function el(tag, attrs, children) {
    const node = document.createElement(tag);
    if (attrs) {
      for (const [k, v] of Object.entries(attrs)) {
        if (k === 'class') node.className = v;
        else if (k === 'text') node.textContent = v;
        else if (k === 'style') node.style.cssText = v;
        else if (k.startsWith('on') && typeof v === 'function') node.addEventListener(k.slice(2), v);
        else node.setAttribute(k, v);
      }
    }
    if (Array.isArray(children)) {
      for (const ch of children) if (ch) node.appendChild(ch);
    }
    return node;
  }

  // ---------- Modal helper ----------
  function openModal(title, bodyNode) {
    $('modalTitle').textContent = title;
    const body = $('modalBody');
    body.innerHTML = '';
    body.appendChild(bodyNode);
    $('modalBackdrop').classList.remove('hidden');
  }

  function closeModal() {
    $('modalBackdrop').classList.add('hidden');
    $('modalBody').innerHTML = '';
  }

  $('modalBackdrop').addEventListener('click', (e) => {
    if (e.target === $('modalBackdrop')) closeModal();
  });

  // ---------- Status banner & Clipboard auto-clear ----------
  let clipTimer = null;
  let clipSeconds = 0;
  let lastCopiedSecret = null;

  function showStatus(msg, active = false, showClearBtn = false) {
    const banner = $('statusBanner');
    $('statusText').textContent = msg;
    banner.classList.remove('hidden');
    banner.classList.toggle('active', active);
    $('clearClipBtn').classList.toggle('hidden', !showClearBtn);
  }

  function hideStatus() {
    $('statusBanner').classList.add('hidden');
  }

  async function clearClipboardNow() {
    clearInterval(clipTimer);
    clipTimer = null;
    clipSeconds = 0;
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        await navigator.clipboard.writeText('');
      }
    } catch { }
    lastCopiedSecret = null;
    showStatus('Clipboard đã được xóa để bảo mật.', false, false);
    setTimeout(() => { if (!clipTimer) hideStatus(); }, 2500);
  }

  $('clearClipBtn').addEventListener('click', clearClipboardNow);

  async function copySecret(text, btn, isSensitive = true) {
    if (!text) return;
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        await navigator.clipboard.writeText(text);
      } else {
        const ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        document.body.appendChild(ta);
        ta.select();
        document.execCommand('copy');
        ta.remove();
      }
      if (btn) {
        const old = btn.textContent;
        btn.textContent = '✓ Đã copy';
        btn.classList.add('btn-copied');
        setTimeout(() => {
          btn.textContent = old;
          btn.classList.remove('btn-copied');
        }, 1200);
      }
      if (isSensitive) {
        lastCopiedSecret = text;
        clipSeconds = CLIPBOARD_CLEAR_SEC;
        clearInterval(clipTimer);
        showStatus(`Đã copy • Tự xóa clipboard sau ${clipSeconds}s`, true, true);
        clipTimer = setInterval(() => {
          clipSeconds--;
          if (clipSeconds <= 0) clearClipboardNow();
          else showStatus(`Đã copy • Tự xóa clipboard sau ${clipSeconds}s`, true, true);
        }, 1000);
      }
    } catch {
      showStatus('Không thể copy tự động (hãy giữ tay để sao chép).', false, false);
    }
  }

  // ---------- Theme ----------
  let isLight = false;
  function applyTheme() {
    document.documentElement.classList.toggle('light', isLight);
    $('themeToggleBtn').textContent = isLight ? '◐ Tối' : '◐ Sáng';
    const metaTheme = document.querySelector('meta[name="theme-color"]');
    if (metaTheme) metaTheme.setAttribute('content', isLight ? '#ffffff' : '#090909');
  }

  $('themeToggleBtn').addEventListener('click', async () => {
    isLight = !isLight;
    applyTheme();
    await kvSet('theme', isLight ? 'light' : 'dark');
  });

  // ---------- Navigation ----------
  function switchTab(tabName) {
    let activeIdx = 0;
    document.querySelectorAll('.nav-btn').forEach((b) => {
      const isAct = b.dataset.tab === tabName;
      b.classList.toggle('active', isAct);
      if (isAct) activeIdx = parseInt(b.dataset.idx || '0', 10);
    });
    const pill = $('navPill');
    if (pill) {
      pill.style.transform = `translateX(calc(${activeIdx * 100}% + ${activeIdx * 6}px))`;
    }
    document.querySelectorAll('.tab-panel').forEach((p) => {
      p.classList.toggle('active', p.id === 'tab-' + tabName);
    });
    const titles = {
      vault: 'B1n Password',
      streak: 'B1n Streak',
      clock: 'B1n Clock',
      notes: 'B1n Notes'
    };
    $('headerTitle').textContent = titles[tabName] || 'B1n Everyday';
    if (tabName === 'vault' && vaultData) refreshTotpDisplay();
    if (tabName === 'streak') renderHabits();
    if (tabName === 'notes') renderNotes();
  }

  document.querySelectorAll('.nav-btn').forEach((btn) => {
    btn.addEventListener('click', () => switchTab(btn.dataset.tab));
  });

  // ---------- VAULT STATE (B1n Password) ----------
  let vaultBytes = null; // Uint8Array (encrypted PVLT)
  let vaultData = null;  // { Accounts: [] }
  let masterPassword = null;
  let maskUsernames = true;
  const revealedIds = new Set();
  let totpInterval = null;
  let totpUpdaters = [];
  let lastActivity = Date.now();

  function touchActivity() { lastActivity = Date.now(); }
  ['pointerdown', 'keydown', 'touchstart'].forEach((ev) => {
    document.addEventListener(ev, touchActivity, { passive: true });
  });

  setInterval(() => {
    if (vaultData && Date.now() - lastActivity >= AUTO_LOCK_MS) {
      lockVault('Đã tự động khóa sau 5 phút không hoạt động.');
    }
  }, 15000);

  function cryptoAvailable() {
    return !!(window.crypto && window.crypto.subtle);
  }

  // ---------- FACE ID / TOUCH ID (WebAuthn + non-extractable AES-GCM key) ----------
  let biometricSupported = false;
  let faceIdConfig = null; // { credId: Uint8Array, key: CryptoKey, iv: Uint8Array, cipher: Uint8Array }

  async function detectBiometrics() {
    try {
      if (window.PublicKeyCredential && typeof PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable === 'function') {
        biometricSupported = await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable();
      }
    } catch {
      biometricSupported = false;
    }
  }

  async function loadFaceIdConfig() {
    const cfg = await kvGet('faceid_cfg', null);
    if (cfg && cfg.credId && cfg.key && cfg.iv && cfg.cipher) {
      faceIdConfig = {
        credId: cfg.credId instanceof Uint8Array ? cfg.credId : new Uint8Array(cfg.credId),
        key: cfg.key,
        iv: cfg.iv instanceof Uint8Array ? cfg.iv : new Uint8Array(cfg.iv),
        cipher: cfg.cipher instanceof Uint8Array ? cfg.cipher : new Uint8Array(cfg.cipher)
      };
    } else {
      faceIdConfig = null;
    }
  }

  async function clearFaceIdConfig() {
    faceIdConfig = null;
    await kvDel('faceid_cfg');
    updateFaceIdButtons();
  }

  function updateFaceIdButtons() {
    const hasExisting = vaultBytes && vaultBytes.length > 0;
    const canShowUnlock = hasExisting && biometricSupported && !!faceIdConfig && cryptoAvailable();
    const unlockBtn = $('faceIdUnlockBtn');
    if (unlockBtn) unlockBtn.classList.toggle('hidden', !canShowUnlock);

    const setupBtn = $('faceIdSetupBtn');
    if (setupBtn) {
      setupBtn.classList.toggle('hidden', !biometricSupported || !cryptoAvailable());
      setupBtn.textContent = faceIdConfig ? 'Face ID: BẬT' : 'Face ID: Tắt';
      setupBtn.classList.toggle('btn-primary', !!faceIdConfig);
      setupBtn.classList.toggle('btn-secondary', !faceIdConfig);
    }
  }

  async function encryptMasterForFaceId(pw, credIdBytes) {
    const key = await crypto.subtle.generateKey(
      { name: 'AES-GCM', length: 256 },
      false, // non-extractable inside IndexedDB
      ['encrypt', 'decrypt']
    );
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const encoded = new TextEncoder().encode(pw);
    try {
      const cipherBuf = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, encoded);
      const cfg = {
        credId: credIdBytes,
        key,
        iv,
        cipher: new Uint8Array(cipherBuf)
      };
      await kvSet('faceid_cfg', cfg);
      faceIdConfig = cfg;
    } finally {
      encoded.fill(0);
    }
  }

  async function enableFaceId() {
    if (!biometricSupported || !masterPassword) return;
    const challenge = crypto.getRandomValues(new Uint8Array(32));
    const userId = crypto.getRandomValues(new Uint8Array(16));
    const cred = await navigator.credentials.create({
      publicKey: {
        challenge,
        rp: { name: 'B1n Everyday', id: location.hostname },
        user: { id: userId, name: 'b1n-vault', displayName: 'B1n Password' },
        pubKeyCredParams: [
          { type: 'public-key', alg: -7 },
          { type: 'public-key', alg: -257 }
        ],
        authenticatorSelection: {
          authenticatorAttachment: 'platform',
          userVerification: 'required',
          residentKey: 'preferred'
        },
        timeout: 60000,
        attestation: 'none'
      }
    });
    if (!cred || !cred.rawId) throw new Error('Không thể khởi tạo khóa Face ID.');
    await encryptMasterForFaceId(masterPassword, new Uint8Array(cred.rawId));
    updateFaceIdButtons();
  }

  async function unlockWithFaceId() {
    if (!faceIdConfig || !vaultBytes) return;
    const btn = $('faceIdUnlockBtn');
    const msgEl = $('lockMsg');
    msgEl.classList.remove('err');
    msgEl.textContent = 'Đang xác thực Face ID...';
    btn.disabled = true;
    btn.classList.add('faceid-scanning');
    try {
      const challenge = crypto.getRandomValues(new Uint8Array(32));
      const assertion = await navigator.credentials.get({
        publicKey: {
          challenge,
          rpId: location.hostname,
          allowCredentials: [{
            id: faceIdConfig.credId,
            type: 'public-key',
            transports: ['internal']
          }],
          userVerification: 'required',
          timeout: 60000
        }
      });
      if (!assertion) throw new Error('Đã hủy xác thực Face ID.');
      msgEl.textContent = 'Đang giải mã kho (AES-256)...';
      const plainBuf = await crypto.subtle.decrypt(
        { name: 'AES-GCM', iv: faceIdConfig.iv },
        faceIdConfig.key,
        faceIdConfig.cipher
      );
      const pw = new TextDecoder().decode(plainBuf);
      const decoded = await VaultCrypto.decryptVault(vaultBytes, pw);
      vaultData = decoded;
      masterPassword = pw;
      openVaultView();
    } catch (err) {
      if (err && err.name === 'NotAllowedError') {
        msgEl.textContent = 'Đã hủy Face ID. Bạn có thể bấm thử lại hoặc nhập mật khẩu chính.';
      } else {
        msgEl.textContent = (err && err.message) ? err.message : 'Xác thực Face ID thất bại.';
        msgEl.classList.add('err');
        triggerLockShake();
      }
    } finally {
      btn.disabled = false;
      btn.classList.remove('faceid-scanning');
    }
  }

  function triggerLockShake() {
    const box = $('vaultLockedView');
    if (!box) return;
    box.classList.remove('shake');
    void box.offsetWidth;
    box.classList.add('shake');
  }

  $('faceIdUnlockBtn').addEventListener('click', unlockWithFaceId);
  $('faceIdSetupBtn').addEventListener('click', async () => {
    if (faceIdConfig) {
      if (!confirm('Tắt mở khóa bằng Face ID / Touch ID?')) return;
      await clearFaceIdConfig();
      showStatus('Đã tắt mở khóa Face ID.', false, false);
      return;
    }
    try {
      await enableFaceId();
      showStatus('✓ Đã bật mở khóa nhanh bằng Face ID / Touch ID!', true, false);
    } catch (err) {
      if (err && err.name === 'NotAllowedError') {
        showStatus('Đã hủy thiết lập Face ID.', false, false);
      } else {
        alert('Không thể bật Face ID: ' + (err.message || err));
      }
    }
  });

  function updateLockView() {
    const hasExisting = vaultBytes && vaultBytes.length > 0;
    $('vaultLockedView').classList.remove('hidden');
    $('vaultOpenView').classList.add('hidden');
    $('confirmPwWrap').classList.toggle('hidden', hasExisting);
    $('resetVaultBtnLock').classList.toggle('hidden', !hasExisting);
    $('unlockBtn').textContent = hasExisting ? 'Mở khóa' : 'Tạo kho mới & Mã hóa';
    $('lockSub').textContent = hasExisting
      ? 'Nhập mật khẩu chính hoặc dùng Face ID để giải mã kho (chuẩn PVLT).'
      : 'Tạo mật khẩu chính để khởi tạo kho mới, hoặc nhập file vault.dat từ máy tính.';
    if (!cryptoAvailable()) {
      $('lockMsg').textContent = '⚠ Trình duyệt đang ở kết nối không bảo mật (HTTP). Hãy mở bằng HTTPS (GitHub Pages) để bật mã hóa AES-256.';
      $('lockMsg').classList.add('err');
      $('unlockBtn').disabled = true;
    } else {
      $('unlockBtn').disabled = false;
    }
    updateFaceIdButtons();
  }

  function lockVault(msg = '') {
    vaultData = null;
    masterPassword = null;
    revealedIds.clear();
    totpUpdaters = [];
    clearInterval(totpInterval);
    totpInterval = null;
    TotpHelper.clearKeyCache();
    $('masterPwInput').value = '';
    $('confirmPwInput').value = '';
    $('lockMsg').textContent = msg;
    $('lockMsg').classList.remove('err');
    updateLockView();
  }

  async function saveVaultToStorage(skipSync = false) {
    if (!vaultData || !masterPassword) return;
    vaultBytes = await VaultCrypto.encryptVault(vaultData, masterPassword);
    await kvSet('vault_pvlt', vaultBytes);
    await kvSet('local_updated_at', new Date().toISOString());
    if (!skipSync) scheduleAutoPush();
  }

  async function loadVaultFromStorage() {
    const stored = await kvGet('vault_pvlt', null);
    if (stored instanceof Uint8Array) vaultBytes = stored;
    else if (typeof stored === 'string' && stored.length > 0) {
      try { vaultBytes = VaultCrypto.base64ToUint8(stored); } catch { vaultBytes = null; }
    } else if (stored && stored.buffer) {
      vaultBytes = new Uint8Array(stored);
    } else {
      vaultBytes = null;
    }
  }

  $('unlockForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!cryptoAvailable()) return;
    const pw = $('masterPwInput').value;
    const msgEl = $('lockMsg');
    msgEl.classList.remove('err');

    if (!pw) {
      msgEl.textContent = 'Vui lòng nhập mật khẩu chính.';
      msgEl.classList.add('err');
      return;
    }

    const hasExisting = vaultBytes && vaultBytes.length > 0;
    if (!hasExisting) {
      const confirm = $('confirmPwInput').value;
      if (pw.length < 4) {
        msgEl.textContent = 'Mật khẩu chính nên dài ít nhất 4 ký tự.';
        msgEl.classList.add('err');
        return;
      }
      if (pw !== confirm) {
        msgEl.textContent = 'Mật khẩu xác nhận không khớp.';
        msgEl.classList.add('err');
        return;
      }
      $('unlockBtn').disabled = true;
      msgEl.textContent = 'Đang tạo kho mã hóa...';
      try {
        vaultData = { Accounts: [] };
        masterPassword = pw;
        await saveVaultToStorage();
        openVaultView();
      } catch (err) {
        msgEl.textContent = err.message || 'Lỗi tạo kho.';
        msgEl.classList.add('err');
        vaultData = null;
        masterPassword = null;
      } finally {
        $('unlockBtn').disabled = false;
      }
      return;
    }

    $('unlockBtn').disabled = true;
    msgEl.textContent = 'Đang giải mã (PBKDF2 200k)...';
    try {
      const decoded = await VaultCrypto.decryptVault(vaultBytes, pw);
      vaultData = decoded;
      masterPassword = pw;
      openVaultView();
    } catch (err) {
      msgEl.textContent = err.message || 'Sai mật khẩu chính.';
      msgEl.classList.add('err');
      triggerLockShake();
    } finally {
      $('unlockBtn').disabled = false;
    }
  });

  function openVaultView() {
    touchActivity();
    $('masterPwInput').value = '';
    $('confirmPwInput').value = '';
    $('lockMsg').textContent = '';
    $('vaultLockedView').classList.add('hidden');
    $('vaultOpenView').classList.remove('hidden');
    updateFaceIdButtons();
    renderAccounts();
  }

  $('lockVaultBtn').addEventListener('click', () => lockVault('Đã khóa kho mật khẩu.'));

  $('resetVaultBtnLock').addEventListener('click', async () => {
    if (!confirm('Xóa kho hiện tại trên trình duyệt này? Hãy chắc chắn bạn đã có file backup vault.dat!')) return;
    await kvDel('vault_pvlt');
    await clearFaceIdConfig();
    vaultBytes = null;
    lockVault('Đã xóa kho cũ. Bạn có thể tạo mới hoặc nhập vault.dat.');
  });

  // Import / Export vault.dat
  $('importVaultBtnLock').addEventListener('click', () => $('vaultFileInput').click());
  $('importVaultBtnOpen').addEventListener('click', () => $('vaultFileInput').click());

  $('vaultFileInput').addEventListener('change', async (e) => {
    const file = e.target.files && e.target.files[0];
    e.target.value = '';
    if (!file) return;
    try {
      const buf = new Uint8Array(await file.arrayBuffer());
      if (buf.length < 85 || buf[0] !== 0x50 || buf[1] !== 0x56 || buf[2] !== 0x4C || buf[3] !== 0x54) {
        alert('File không phải định dạng chuẩn B1n Password (PVLT).');
        return;
      }
      vaultBytes = buf;
      await kvSet('vault_pvlt', vaultBytes);
      await clearFaceIdConfig();
      lockVault(`Đã nhập "${file.name}" (${buf.length} bytes). Nhập mật khẩu chính để mở.`);
    } catch (err) {
      alert('Không thể đọc file: ' + (err.message || err));
    }
  });

  $('exportVaultBtn').addEventListener('click', async () => {
    if (!vaultData || !masterPassword) return;
    try {
      await saveVaultToStorage();
      const blob = new Blob([vaultBytes], { type: 'application/octet-stream' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'vault.dat';
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
      showStatus('Đã xuất file vault.dat (mở trực tiếp được trên B1n Password PC).', false, false);
    } catch (err) {
      alert('Lỗi xuất file: ' + err.message);
    }
  });

  // Search & Mask toggle
  $('vaultSearch').addEventListener('input', renderAccounts);
  $('toggleMaskBtn').addEventListener('click', () => {
    maskUsernames = !maskUsernames;
    $('toggleMaskBtn').textContent = maskUsernames ? 'Hiện TK' : 'Ẩn TK';
    renderAccounts();
  });

  async function refreshTotpDisplay() {
    if (!totpUpdaters.length) return;
    const rem = TotpHelper.getRemainingSeconds(30);
    for (const fn of totpUpdaters) {
      await fn(rem);
    }
  }

  function renderAccounts() {
    const list = $('accountList');
    list.innerHTML = '';
    totpUpdaters = [];
    clearInterval(totpInterval);
    totpInterval = null;

    if (!vaultData) return;
    const q = $('vaultSearch').value.trim().toLowerCase();
    const accounts = vaultData.Accounts.filter((a) => {
      if (!q) return true;
      return [a.Title, a.Username, a.Note].some((s) => String(s || '').toLowerCase().includes(q));
    });

    if (!accounts.length) {
      list.appendChild(el('div', {
        class: 'empty-state',
        text: vaultData.Accounts.length
          ? 'Không tìm thấy tài khoản khớp từ khóa.'
          : 'Chưa có tài khoản nào. Bấm "+ Thêm TK", "+ Nhập 2FA" hoặc "⤓ Nhập" file vault.dat.'
      }));
      return;
    }

    let accIdx = 0;
    for (const acc of accounts) {
      const card = el('div', { class: 'card card-anim', style: `animation-delay:${Math.min(accIdx++ * 30, 210)}ms;` });

      // Row 1: Title + actions
      const header = el('div', { class: 'row-between' }, [
        el('div', { class: 'acc-title', text: acc.Title || '(Không tên)' }),
        el('div', { class: 'row', style: 'gap:5px;flex-shrink:0;' }, [
          el('button', {
            class: 'btn btn-secondary btn-sm',
            type: 'button',
            text: 'Sửa',
            onclick: () => openAccountModal(acc)
          }),
          el('button', {
            class: 'btn btn-danger btn-sm',
            type: 'button',
            text: 'Xóa',
            onclick: async () => {
              if (!confirm(`Xóa tài khoản "${acc.Title}"?`)) return;
              vaultData.Accounts = vaultData.Accounts.filter((x) => x.Id !== acc.Id);
              revealedIds.delete(acc.Id);
              await saveVaultToStorage();
              renderAccounts();
            }
          })
        ])
      ]);
      card.appendChild(header);

      // Row 2: Username
      if (acc.Username) {
        const copyUserBtn = el('button', { class: 'btn btn-secondary btn-sm', type: 'button', text: 'Copy TK' });
        copyUserBtn.addEventListener('click', () => copySecret(acc.Username, copyUserBtn, false));
        card.appendChild(el('div', { class: 'acc-row' }, [
          el('div', { class: 'acc-meta' }, [
            el('div', { class: 'acc-lbl', text: 'Tài khoản' }),
            el('div', { class: 'acc-val', text: maskUsernames ? maskText(acc.Username) : acc.Username })
          ]),
          copyUserBtn
        ]));
      }

      // Row 3: Password
      if (acc.Password) {
        const isRev = revealedIds.has(acc.Id);
        const revBtn = el('button', {
          class: 'btn btn-secondary btn-sm',
          type: 'button',
          text: isRev ? 'Ẩn' : 'Hiện',
          onclick: () => {
            if (revealedIds.has(acc.Id)) revealedIds.delete(acc.Id);
            else revealedIds.add(acc.Id);
            renderAccounts();
          }
        });
        const copyPwBtn = el('button', { class: 'btn btn-primary btn-sm', type: 'button', text: 'Copy MK' });
        copyPwBtn.addEventListener('click', () => copySecret(acc.Password, copyPwBtn, true));

        card.appendChild(el('div', { class: 'acc-row' }, [
          el('div', { class: 'acc-meta' }, [
            el('div', { class: 'acc-lbl', text: 'Mật khẩu' }),
            el('div', { class: 'acc-val', text: isRev ? acc.Password : '••••••••••••' })
          ]),
          el('div', { class: 'row', style: 'gap:5px;flex-shrink:0;' }, [revBtn, copyPwBtn])
        ]));
      }

      // Row 4: TOTP 2FA
      if (acc.TotpSecret) {
        const codeEl = el('span', { class: 'totp-code', text: '--- ---' });
        const badgeEl = el('span', { class: 'totp-badge', text: '30s' });
        const copy2FaBtn = el('button', { class: 'btn btn-primary btn-sm', type: 'button', text: 'Copy 2FA' });
        let latestRaw = '';
        copy2FaBtn.addEventListener('click', () => copySecret(latestRaw, copy2FaBtn, true));

        card.appendChild(el('div', { class: 'acc-row' }, [
          el('div', { class: 'acc-meta' }, [
            el('div', { class: 'acc-lbl', text: 'Mã 2FA (TOTP)' }),
            el('div', { class: 'row', style: 'gap:8px;margin-top:2px;' }, [codeEl, badgeEl])
          ]),
          copy2FaBtn
        ]));

        totpUpdaters.push(async (rem) => {
          try {
            const raw = await TotpHelper.generateCode(acc.TotpSecret);
            latestRaw = raw;
            codeEl.textContent = TotpHelper.formatCode(raw);
            badgeEl.textContent = `${rem}s`;
            badgeEl.classList.toggle('low', rem <= 5);
          } catch {
            codeEl.textContent = 'Lỗi key';
          }
        });
      }

      // Row 5: Note
      if (acc.Note) {
        card.appendChild(el('div', { class: 'acc-note', text: acc.Note }));
      }

      list.appendChild(card);
    }

    if (totpUpdaters.length) {
      refreshTotpDisplay();
      totpInterval = setInterval(refreshTotpDisplay, 1000);
    }
  }

  // Add / Edit Account Modal
  function openAccountModal(existing = null) {
    const isEdit = !!existing;
    const form = el('form');

    const titleIn = el('input', { class: 'input', type: 'text', placeholder: 'VD: Google, GitHub, Facebook...', value: existing ? (existing.Title || '') : '' });
    const userIn = el('input', { class: 'input', type: 'text', placeholder: 'Email / số điện thoại / username', value: existing ? (existing.Username || '') : '' });
    const pwIn = el('input', { class: 'input grow', type: 'password', placeholder: 'Mật khẩu tài khoản', value: existing ? (existing.Password || '') : '' });
    const totpIn = el('input', { class: 'input', type: 'text', placeholder: 'Base32 hoặc link otpauth:// (tùy chọn)', value: existing ? (existing.TotpSecret || '') : '' });
    const noteIn = el('textarea', { class: 'textarea', placeholder: 'Ghi chú thêm (mã khôi phục, liên kết...)' });
    if (existing && existing.Note) noteIn.value = existing.Note;

    const eyeBtn = el('button', {
      class: 'btn btn-secondary btn-sm',
      type: 'button',
      text: 'Hiện',
      onclick: () => {
        const show = pwIn.type === 'password';
        pwIn.type = show ? 'text' : 'password';
        eyeBtn.textContent = show ? 'Ẩn' : 'Hiện';
      }
    });
    const genBtn = el('button', {
      class: 'btn btn-secondary btn-sm',
      type: 'button',
      text: 'Tạo MK',
      onclick: () => {
        pwIn.value = VaultCrypto.generateStrongPassword(16);
        pwIn.type = 'text';
        eyeBtn.textContent = 'Ẩn';
      }
    });

    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tên dịch vụ / ứng dụng *' }), titleIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tài khoản / Email' }), userIn]));
    form.appendChild(el('div', { class: 'field' }, [
      el('label', { class: 'field-label', text: 'Mật khẩu' }),
      el('div', { class: 'row', style: 'gap:6px;' }, [pwIn, eyeBtn, genBtn])
    ]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Khóa 2FA (Tùy chọn)' }), totpIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Ghi chú' }), noteIn]));

    const actions = el('div', { class: 'row', style: 'justify-content:flex-end;margin-top:8px;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Lưu & Mã hóa' })
    ]);
    form.appendChild(actions);

    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      const title = titleIn.value.trim();
      if (!title) { alert('Vui lòng nhập tên dịch vụ.'); return; }

      let totpClean = '';
      const rawTotp = totpIn.value.trim();
      if (rawTotp) {
        try {
          const parsed = TotpHelper.parseInput(rawTotp);
          totpClean = parsed[0] ? parsed[0].SecretBase32 : '';
        } catch (err) {
          alert(err.message);
          return;
        }
      }

      if (isEdit) {
        existing.Title = title;
        existing.Username = userIn.value.trim();
        existing.Password = pwIn.value;
        existing.TotpSecret = totpClean;
        existing.Note = noteIn.value.trim();
        existing.UpdatedAt = nowIsoLocal();
      } else {
        vaultData.Accounts.unshift({
          Id: uid(),
          Title: title,
          Username: userIn.value.trim(),
          Password: pwIn.value,
          TotpSecret: totpClean,
          Note: noteIn.value.trim(),
          UpdatedAt: nowIsoLocal()
        });
      }

      await saveVaultToStorage();
      closeModal();
      renderAccounts();
    });

    openModal(isEdit ? 'Sửa tài khoản' : 'Thêm tài khoản mới', form);
  }

  $('addAccBtn').addEventListener('click', () => openAccountModal(null));

  // Import Google Authenticator Modal
  $('import2FaBtn').addEventListener('click', () => {
    const form = el('form');
    const hint = el('div', {
      class: 'hint',
      text: 'Hỗ trợ: link Google Authenticator Export (otpauth-migration://offline?data=...), link otpauth://totp/..., hoặc chuỗi khóa Base32.'
    });
    const inArea = el('textarea', { class: 'textarea', placeholder: 'Dán link otpauth-migration:// hoặc khóa Base32 vào đây...' });
    form.appendChild(hint);
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Nội dung 2FA' }), inArea]));
    form.appendChild(el('div', { class: 'row', style: 'justify-content:flex-end;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Nhập & Mã hóa' })
    ]));

    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      try {
        const items = TotpHelper.parseInput(inArea.value);
        if (!items.length) { alert('Không tìm thấy tài khoản 2FA hợp lệ.'); return; }
        for (const it of items) {
          vaultData.Accounts.push({
            Id: uid(),
            Title: it.Title,
            Username: it.Username,
            Password: '',
            TotpSecret: it.SecretBase32,
            Note: 'Nhập từ 2FA',
            UpdatedAt: nowIsoLocal()
          });
        }
        await saveVaultToStorage();
        closeModal();
        renderAccounts();
        showStatus(`Đã nhập và mã hóa ${items.length} tài khoản 2FA.`, false, false);
      } catch (err) {
        alert(err.message);
      }
    });

    openModal('Nhập Google Authenticator (2FA)', form);
  });

  // Change Master Password Modal
  $('changeMasterBtn').addEventListener('click', () => {
    const form = el('form');
    const oldIn = el('input', { class: 'input', type: 'password', autocomplete: 'current-password' });
    const newIn = el('input', { class: 'input', type: 'password', autocomplete: 'new-password' });
    const cfIn = el('input', { class: 'input', type: 'password', autocomplete: 'new-password' });
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Mật khẩu chính hiện tại' }), oldIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Mật khẩu chính mới' }), newIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Nhập lại mật khẩu mới' }), cfIn]));
    form.appendChild(el('div', { class: 'row', style: 'justify-content:flex-end;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Cập nhật' })
    ]));

    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      if (oldIn.value !== masterPassword) { alert('Mật khẩu chính hiện tại không đúng.'); return; }
      if (newIn.value.length < 4) { alert('Mật khẩu mới cần ít nhất 4 ký tự.'); return; }
      if (newIn.value !== cfIn.value) { alert('Mật khẩu xác nhận không khớp.'); return; }
      masterPassword = newIn.value;
      await saveVaultToStorage();
      if (faceIdConfig && faceIdConfig.credId) {
        await encryptMasterForFaceId(masterPassword, faceIdConfig.credId);
      }
      closeModal();
      showStatus('Đã đổi mật khẩu chính và mã hóa lại toàn bộ kho.', false, false);
    });

    openModal('Đổi mật khẩu chính', form);
  });

  // ---------- STREAK ----------
  let habits = [];

  function calcCurrentStreak(datesSet) {
    let count = 0;
    let offset = datesSet.has(todayKey(0)) ? 0 : -1;
    while (datesSet.has(todayKey(offset))) {
      count++;
      offset--;
    }
    return count;
  }

  function calcBestStreak(dates) {
    if (!dates.length) return 0;
    const sorted = Array.from(new Set(dates)).sort();
    let best = 1, cur = 1;
    for (let i = 1; i < sorted.length; i++) {
      const prev = new Date(sorted[i - 1] + 'T00:00:00');
      const curr = new Date(sorted[i] + 'T00:00:00');
      const diff = Math.round((curr - prev) / 86400000);
      if (diff === 1) { cur++; if (cur > best) best = cur; }
      else cur = 1;
    }
    return best;
  }

  async function saveHabits(skipSync = false) {
    await kvSet('habits', habits);
    await kvSet('local_updated_at', new Date().toISOString());
    if (!skipSync) scheduleAutoPush();
  }

  function renderHabits() {
    const list = $('habitList');
    list.innerHTML = '';
    const tKey = todayKey(0);
    let doneToday = 0;

    if (!habits.length) {
      $('streakSummary').textContent = 'Hôm nay: 0/0 hoàn thành';
      list.appendChild(el('div', { class: 'empty-state', text: 'Chưa có mục tiêu nào. Bấm "+ Thêm mục tiêu" để bắt đầu giữ chuỗi.' }));
      return;
    }

    const dayLabels = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
    for (const h of habits) {
      const set = new Set(h.dates || []);
      const isDone = set.has(tKey);
      if (isDone) doneToday++;
      const cur = calcCurrentStreak(set);
      const best = calcBestStreak(h.dates || []);

      const checkBtn = el('button', {
        class: isDone ? 'btn btn-primary btn-sm' : 'btn btn-secondary btn-sm',
        type: 'button',
        text: isDone ? '✓ Đã xong' : 'Check-in',
        onclick: async () => {
          const s = new Set(h.dates || []);
          if (s.has(tKey)) s.delete(tKey);
          else s.add(tKey);
          h.dates = Array.from(s);
          await saveHabits();
          renderHabits();
        }
      });

      const delBtn = el('button', {
        class: 'btn btn-danger btn-sm',
        type: 'button',
        text: 'Xóa',
        onclick: async () => {
          if (!confirm(`Xóa mục tiêu "${h.name}"?`)) return;
          habits = habits.filter((x) => x.id !== h.id);
          await saveHabits();
          renderHabits();
        }
      });

      const week = el('div', { class: 'week-strip' });
      for (let off = -6; off <= 0; off++) {
        const k = todayKey(off);
        const dt = new Date(k + 'T00:00:00');
        const cls = 'day-dot' + (set.has(k) ? ' done' : '') + (off === 0 ? ' today' : '');
        week.appendChild(el('div', { class: cls, text: dayLabels[dt.getDay()] }));
      }

      const card = el('div', { class: 'card card-anim', style: `animation-delay:${Math.min(habits.indexOf(h) * 35, 210)}ms;` }, [
        el('div', { class: 'row-between' }, [
          el('div', { class: 'grow' }, [
            el('div', { class: 'acc-title', text: h.name }),
            el('div', { style: 'font-size:12px;color:var(--text-secondary);margin-top:2px;', text: `Kỷ lục: ${best} ngày` })
          ]),
          el('div', { class: 'row', style: 'gap:8px;flex-shrink:0;' }, [
            el('div', { style: 'text-align:right;' }, [
              el('div', { class: 'streak-count', text: `🔥 ${cur}` })
            ])
          ])
        ]),
        week,
        el('div', { class: 'row-between', style: 'margin-top:10px;' }, [
          checkBtn,
          delBtn
        ])
      ]);
      list.appendChild(card);
    }

    $('streakSummary').textContent = `Hôm nay: ${doneToday}/${habits.length} hoàn thành`;
  }

  $('addHabitBtn').addEventListener('click', () => {
    const form = el('form');
    const nameIn = el('input', { class: 'input', type: 'text', placeholder: 'VD: Ôn Vật lý 30 phút, Tập thể dục, Đọc sách...' });
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tên thói quen / mục tiêu' }), nameIn]));
    form.appendChild(el('div', { class: 'row', style: 'justify-content:flex-end;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Thêm' })
    ]));
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      const name = nameIn.value.trim();
      if (!name) return;
      habits.unshift({ id: uid(), name, dates: [] });
      await saveHabits();
      closeModal();
      renderHabits();
    });
    openModal('Thêm mục tiêu Streak', form);
  });

  // ---------- CLOCK / STOPWATCH / TIMER ----------
  document.querySelectorAll('.seg-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.seg-btn').forEach((b) => b.classList.toggle('active', b === btn));
      const mode = btn.dataset.clockMode;
      $('clockNowPane').classList.toggle('hidden', mode !== 'now');
      $('clockStopwatchPane').classList.toggle('hidden', mode !== 'stopwatch');
      $('clockTimerPane').classList.toggle('hidden', mode !== 'timer');
    });
  });

  function updateLiveClock() {
    const d = new Date();
    const p = (n) => String(n).padStart(2, '0');
    $('liveClock').textContent = `${p(d.getHours())}:${p(d.getMinutes())}:${p(d.getSeconds())}`;
    const days = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
    $('liveDate').textContent = `${days[d.getDay()]}, ${p(d.getDate())}/${p(d.getMonth() + 1)}/${d.getFullYear()}`;
  }
  updateLiveClock();
  setInterval(updateLiveClock, 500);

  // Stopwatch
  let swRunning = false;
  let swStartAt = 0;
  let swElapsed = 0;
  let swRaf = null;
  let swLaps = [];

  function fmtSw(ms) {
    const centis = Math.floor(ms / 10);
    const cs = centis % 100;
    const totalSec = Math.floor(ms / 1000);
    const s = totalSec % 60;
    const m = Math.floor(totalSec / 60) % 60;
    const h = Math.floor(totalSec / 3600);
    const p = (n) => String(n).padStart(2, '0');
    return (h > 0 ? `${p(h)}:` : '') + `${p(m)}:${p(s)}.${p(cs)}`;
  }

  function swTick() {
    if (!swRunning) return;
    $('swDisplay').textContent = fmtSw(swElapsed + (performance.now() - swStartAt));
    swRaf = requestAnimationFrame(swTick);
  }

  $('swStartBtn').addEventListener('click', () => {
    if (swRunning) {
      swElapsed += performance.now() - swStartAt;
      swRunning = false;
      cancelAnimationFrame(swRaf);
      $('swStartBtn').textContent = 'Tiếp tục';
    } else {
      swStartAt = performance.now();
      swRunning = true;
      $('swStartBtn').textContent = 'Tạm dừng';
      swTick();
    }
  });

  $('swLapBtn').addEventListener('click', () => {
    const cur = swRunning ? swElapsed + (performance.now() - swStartAt) : swElapsed;
    if (cur <= 0) return;
    swLaps.unshift(fmtSw(cur));
    const list = $('swLaps');
    list.innerHTML = '';
    swLaps.forEach((val, idx) => {
      list.appendChild(el('div', { class: 'lap-item' }, [
        el('span', { text: `Vòng ${swLaps.length - idx}` }),
        el('span', { text: val })
      ]));
    });
  });

  $('swResetBtn').addEventListener('click', () => {
    swRunning = false;
    swElapsed = 0;
    swLaps = [];
    cancelAnimationFrame(swRaf);
    $('swDisplay').textContent = '00:00.00';
    $('swStartBtn').textContent = 'Bắt đầu';
    $('swLaps').innerHTML = '';
  });

  // Countdown Timer / Pomodoro
  let tmDurationMs = 25 * 60 * 1000;
  let tmLeftMs = tmDurationMs;
  let tmRunning = false;
  let tmEndAt = 0;
  let tmInterval = null;

  function fmtTimer(ms) {
    const totalSec = Math.max(0, Math.ceil(ms / 1000));
    const h = Math.floor(totalSec / 3600);
    const m = Math.floor((totalSec % 3600) / 60);
    const s = totalSec % 60;
    const p = (n) => String(n).padStart(2, '0');
    return h > 0 ? `${p(h)}:${p(m)}:${p(s)}` : `${p(m)}:${p(s)}`;
  }

  function playBeep() {
    try {
      const ctx = new (window.AudioContext || window.webkitAudioContext)();
      for (let i = 0; i < 3; i++) {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'sine';
        osc.frequency.value = 880;
        gain.gain.value = 0.14;
        osc.connect(gain);
        gain.connect(ctx.destination);
        const st = ctx.currentTime + i * 0.25;
        osc.start(st);
        osc.stop(st + 0.16);
      }
    } catch { }
  }

  function setTimerMinutes(min) {
    const m = Math.max(1, Math.min(180, parseInt(min, 10) || 25));
    tmRunning = false;
    clearInterval(tmInterval);
    tmDurationMs = m * 60 * 1000;
    tmLeftMs = tmDurationMs;
    $('tmCustomMin').value = String(m);
    $('tmDisplay').textContent = fmtTimer(tmLeftMs);
    $('tmStartBtn').textContent = 'Bắt đầu';
  }

  document.querySelectorAll('.tm-preset').forEach((b) => {
    b.addEventListener('click', () => setTimerMinutes(b.dataset.min));
  });
  $('tmSetBtn').addEventListener('click', () => setTimerMinutes($('tmCustomMin').value));

  $('tmStartBtn').addEventListener('click', () => {
    if (tmRunning) {
      tmLeftMs = Math.max(0, tmEndAt - Date.now());
      tmRunning = false;
      clearInterval(tmInterval);
      $('tmStartBtn').textContent = 'Tiếp tục';
    } else {
      if (tmLeftMs <= 0) tmLeftMs = tmDurationMs;
      tmEndAt = Date.now() + tmLeftMs;
      tmRunning = true;
      $('tmStartBtn').textContent = 'Tạm dừng';
      tmInterval = setInterval(() => {
        tmLeftMs = tmEndAt - Date.now();
        if (tmLeftMs <= 0) {
          tmLeftMs = 0;
          tmRunning = false;
          clearInterval(tmInterval);
          $('tmDisplay').textContent = '00:00';
          $('tmStartBtn').textContent = 'Bắt đầu';
          playBeep();
          showStatus('⏰ Đã hết giờ đếm ngược!', true, false);
        } else {
          $('tmDisplay').textContent = fmtTimer(tmLeftMs);
        }
      }, 200);
    }
  });

  $('tmResetBtn').addEventListener('click', () => setTimerMinutes(Math.round(tmDurationMs / 60000)));

  // ---------- NOTES ----------
  let notes = [];
  async function saveNotes(skipSync = false) {
    await kvSet('notes', notes);
    await kvSet('local_updated_at', new Date().toISOString());
    if (!skipSync) scheduleAutoPush();
  }

  function renderNotes() {
    const list = $('noteList');
    list.innerHTML = '';
    const q = $('noteSearch').value.trim().toLowerCase();
    const sorted = notes
      .filter((n) => !q || String(n.title || '').toLowerCase().includes(q) || String(n.body || '').toLowerCase().includes(q))
      .sort((a, b) => (b.pinned ? 1 : 0) - (a.pinned ? 1 : 0) || String(b.updatedAt || '').localeCompare(String(a.updatedAt || '')));

    if (!sorted.length) {
      list.appendChild(el('div', {
        class: 'empty-state',
        text: notes.length ? 'Không tìm thấy ghi chú phù hợp.' : 'Chưa có ghi chú nào. Bấm "+ Ghi chú" để tạo.'
      }));
      return;
    }

    let noteIdx = 0;
    for (const n of sorted) {
      const card = el('div', { class: 'card card-anim', style: `animation-delay:${Math.min(noteIdx++ * 30, 210)}ms;` }, [
        el('div', { class: 'row-between' }, [
          el('div', { class: 'note-title', text: (n.pinned ? '📌 ' : '') + (n.title || '(Không tiêu đề)') }),
          el('div', { class: 'row', style: 'gap:5px;flex-shrink:0;' }, [
            el('button', {
              class: 'btn btn-secondary btn-sm',
              type: 'button',
              text: n.pinned ? 'Bỏ ghim' : 'Ghim',
              onclick: async () => {
                n.pinned = !n.pinned;
                await saveNotes();
                renderNotes();
              }
            }),
            el('button', {
              class: 'btn btn-secondary btn-sm',
              type: 'button',
              text: 'Sửa',
              onclick: () => openNoteModal(n)
            }),
            el('button', {
              class: 'btn btn-danger btn-sm',
              type: 'button',
              text: 'Xóa',
              onclick: async () => {
                if (!confirm(`Xóa ghi chú "${n.title || 'này'}"?`)) return;
                notes = notes.filter((x) => x.id !== n.id);
                await saveNotes();
                renderNotes();
              }
            })
          ])
        ]),
        n.body ? el('div', { class: 'note-body', text: n.body }) : null,
        el('div', { class: 'note-time', text: `Cập nhật: ${n.updatedAt || ''}` })
      ]);
      list.appendChild(card);
    }
  }

  function openNoteModal(existing = null) {
    const isEdit = !!existing;
    const form = el('form');
    const titleIn = el('input', { class: 'input', type: 'text', placeholder: 'Tiêu đề ghi chú...', value: existing ? (existing.title || '') : '' });
    const bodyIn = el('textarea', { class: 'textarea', style: 'min-height:150px;', placeholder: 'Nội dung ghi chú...' });
    if (existing && existing.body) bodyIn.value = existing.body;

    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tiêu đề' }), titleIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Nội dung' }), bodyIn]));
    form.appendChild(el('div', { class: 'row', style: 'justify-content:flex-end;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Lưu ghi chú' })
    ]));

    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      const title = titleIn.value.trim();
      const body = bodyIn.value.trim();
      if (!title && !body) { alert('Hãy nhập tiêu đề hoặc nội dung.'); return; }
      if (isEdit) {
        existing.title = title;
        existing.body = body;
        existing.updatedAt = nowIsoLocal();
      } else {
        notes.unshift({ id: uid(), title, body, pinned: false, updatedAt: nowIsoLocal() });
      }
      await saveNotes();
      closeModal();
      renderNotes();
    });

    openModal(isEdit ? 'Sửa ghi chú' : 'Ghi chú mới', form);
  }

  $('addNoteBtn').addEventListener('click', () => openNoteModal(null));
  $('noteSearch').addEventListener('input', renderNotes);

  // ---------- GITHUB PRIVATE GIST SYNC ----------
  let syncCfg = null; // { token, gistId, autoPush, lastSync }
  let autoPushTimer = null;
  let syncBusy = false;

  function updateSyncButtonUI(state = 'idle') {
    const btn = $('syncBtn');
    if (!btn) return;
    if (state === 'syncing') {
      btn.textContent = '☁ Đang đồng bộ...';
      btn.disabled = true;
    } else {
      btn.disabled = false;
      btn.textContent = (syncCfg && syncCfg.token && syncCfg.gistId) ? '☁ Sync ✓' : '☁ Sync';
    }
  }

  function buildSyncPayload() {
    return {
      version: 1,
      updatedAt: new Date().toISOString(),
      vault_pvlt_b64: vaultBytes && vaultBytes.length ? VaultCrypto.uint8ToBase64(vaultBytes) : '',
      habits: Array.isArray(habits) ? habits : [],
      notes: Array.isArray(notes) ? notes : []
    };
  }

  async function applyPulledPayload(remote, silent = false) {
    let vaultChanged = false;
    if (remote.vault_pvlt_b64) {
      const incomingBytes = VaultCrypto.base64ToUint8(remote.vault_pvlt_b64);
      if (incomingBytes.length >= 85 && incomingBytes[0] === 0x50 && incomingBytes[1] === 0x56 && incomingBytes[2] === 0x4C && incomingBytes[3] === 0x54) {
        vaultBytes = incomingBytes;
        await kvSet('vault_pvlt', vaultBytes);
        vaultChanged = true;
      }
    }
    if (Array.isArray(remote.habits)) {
      habits = remote.habits;
      await kvSet('habits', habits);
    }
    if (Array.isArray(remote.notes)) {
      notes = remote.notes;
      await kvSet('notes', notes);
    }
    if (remote.updatedAt) {
      await kvSet('local_updated_at', remote.updatedAt);
    }

    // Nếu đang mở khóa và có masterPassword thì giải mã lại luôn dữ liệu mới
    if (vaultChanged && vaultData && masterPassword) {
      try {
        vaultData = await VaultCrypto.decryptVault(vaultBytes, masterPassword);
        renderAccounts();
      } catch {
        lockVault('Kho từ Gist đã đổi mật khẩu chính. Hãy nhập mật khẩu mới để mở.');
      }
    } else if (vaultChanged && !vaultData) {
      updateLockView();
    }
    renderHabits();
    renderNotes();
    if (!silent) showStatus('✓ Đã tải & cập nhật dữ liệu mới nhất từ GitHub Gist!', true, false);
  }

  async function doPushSync(silent = false) {
    if (syncBusy || !syncCfg || !syncCfg.token) return;
    if (!navigator.onLine) {
      if (!silent) showStatus('Đang ngoại tuyến — không thể đồng bộ.', false, false);
      return;
    }
    syncBusy = true;
    updateSyncButtonUI('syncing');
    try {
      const payload = buildSyncPayload();
      let res;
      if (syncCfg.gistId) {
        res = await GistSync.pushGist(syncCfg.token, syncCfg.gistId, payload);
      } else {
        res = await GistSync.createGist(syncCfg.token, payload);
        syncCfg.gistId = res.gistId;
      }
      syncCfg.lastSync = nowIsoLocal();
      await kvSet('sync_cfg', syncCfg);
      await kvSet('local_updated_at', payload.updatedAt);
      if (!silent) showStatus('✓ Đã đẩy kho mã hóa lên GitHub Private Gist!', true, false);
    } catch (err) {
      if (!silent) showStatus('Lỗi Sync: ' + (err.message || err), false, false);
    } finally {
      syncBusy = false;
      updateSyncButtonUI('idle');
    }
  }

  async function doPullSync(silent = false, onlyIfNewer = false) {
    if (syncBusy || !syncCfg || !syncCfg.token || !syncCfg.gistId) return;
    if (!navigator.onLine) {
      if (!silent) showStatus('Đang ngoại tuyến — không thể tải dữ liệu.', false, false);
      return;
    }
    syncBusy = true;
    updateSyncButtonUI('syncing');
    try {
      const remote = await GistSync.pullGist(syncCfg.token, syncCfg.gistId);
      if (onlyIfNewer) {
        const localTs = await kvGet('local_updated_at', '');
        const hasLocalVault = vaultBytes && vaultBytes.length > 0;
        if (hasLocalVault && localTs && remote.updatedAt && remote.updatedAt <= localTs) {
          return;
        }
      }
      await applyPulledPayload(remote, silent);
      syncCfg.lastSync = nowIsoLocal();
      await kvSet('sync_cfg', syncCfg);
    } catch (err) {
      if (!silent) showStatus('Lỗi tải Gist: ' + (err.message || err), false, false);
    } finally {
      syncBusy = false;
      updateSyncButtonUI('idle');
    }
  }

  function scheduleAutoPush() {
    if (!syncCfg || !syncCfg.token || !syncCfg.gistId || !syncCfg.autoPush) return;
    clearTimeout(autoPushTimer);
    autoPushTimer = setTimeout(() => { doPushSync(true); }, 1200);
  }

  function openSyncModal() {
    const wrap = el('div');

    const hint = el('div', { class: 'hint' });
    hint.appendChild(document.createTextNode('Kho mật khẩu được mã hóa AES-256 (PVLT) trước khi gửi lên GitHub Secret Gist. Token chỉ cần duy nhất quyền '));
    hint.appendChild(el('strong', { text: 'gist' }));
    hint.appendChild(document.createTextNode(' — '));
    hint.appendChild(el('a', {
      href: 'https://github.com/settings/tokens/new?scopes=gist&description=B1n-Everyday-Sync',
      target: '_blank',
      rel: 'noopener noreferrer',
      style: 'color:var(--text-primary);text-decoration:underline;',
      text: 'Tạo Token tại đây ↗'
    }));
    wrap.appendChild(hint);

    // Quick connect input (paste GIST_ID|TOKEN on device 2)
    const quickIn = el('input', { class: 'input grow', type: 'password', placeholder: 'Dán mã nối nhanh b1n-sync://... (cho máy thứ 2)' });
    const applyQuickBtn = el('button', {
      class: 'btn btn-secondary btn-sm',
      type: 'button',
      text: 'Điền',
      onclick: () => {
        const parsed = GistSync.parseQuickString(quickIn.value);
        if (!parsed) { alert('Mã nối nhanh không đúng định dạng (GIST_ID|TOKEN).'); return; }
        gistIn.value = parsed.gistId;
        tokenIn.value = parsed.token;
        quickIn.value = '';
      }
    });
    wrap.appendChild(el('div', { class: 'field' }, [
      el('label', { class: 'field-label', text: 'Nối nhanh thiết bị thứ 2 (Tùy chọn)' }),
      el('div', { class: 'row', style: 'gap:6px;' }, [quickIn, applyQuickBtn])
    ]));

    const tokenIn = el('input', { class: 'input', type: 'password', autocomplete: 'off', placeholder: 'ghp_... (Token chỉ có quyền gist)', value: syncCfg ? (syncCfg.token || '') : '' });
    const gistIn = el('input', { class: 'input', type: 'text', autocomplete: 'off', placeholder: 'Để trống ở máy 1 (tự tạo Secret Gist mới)', value: syncCfg ? (syncCfg.gistId || '') : '' });
    const autoCheck = el('input', { type: 'checkbox' });
    autoCheck.checked = syncCfg ? !!syncCfg.autoPush : true;

    wrap.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'GitHub Token (quyền gist) *' }), tokenIn]));
    wrap.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Gist ID' }), gistIn]));
    wrap.appendChild(el('label', { class: 'row', style: 'font-size:12.5px;margin-bottom:12px;cursor:pointer;' }, [
      autoCheck,
      el('span', { text: 'Tự động đẩy lên Gist mỗi khi thêm/sửa dữ liệu' })
    ]));

    const statusLine = el('div', {
      style: 'font-size:12px;color:var(--text-secondary);margin-bottom:12px;',
      text: syncCfg && syncCfg.lastSync ? `Đồng bộ gần nhất: ${syncCfg.lastSync}` : 'Chưa đồng bộ lần nào.'
    });
    wrap.appendChild(statusLine);

    async function saveCfgFromInputs() {
      const token = tokenIn.value.trim();
      const gistId = gistIn.value.trim();
      if (!token) { alert('Vui lòng nhập GitHub Token.'); return false; }
      syncCfg = {
        token,
        gistId,
        autoPush: autoCheck.checked,
        lastSync: syncCfg ? syncCfg.lastSync : ''
      };
      await kvSet('sync_cfg', syncCfg);
      updateSyncButtonUI('idle');
      return true;
    }

    const pushBtn = el('button', {
      class: 'btn btn-primary btn-sm',
      type: 'button',
      text: '⤒ Lưu & Đẩy lên',
      onclick: async () => {
        if (!(await saveCfgFromInputs())) return;
        pushBtn.disabled = true;
        statusLine.textContent = syncCfg.gistId ? 'Đang đẩy dữ liệu lên Gist...' : 'Đang tạo Secret Gist mới & đẩy dữ liệu...';
        await doPushSync(false);
        pushBtn.disabled = false;
        if (syncCfg && syncCfg.gistId) {
          gistIn.value = syncCfg.gistId;
          statusLine.textContent = `✓ Đã đồng bộ (${syncCfg.lastSync}) • Gist ID: ${syncCfg.gistId}`;
          copyQuickBtn.classList.remove('hidden');
          discBtn.classList.remove('hidden');
        }
      }
    });

    const pullBtn = el('button', {
      class: 'btn btn-secondary btn-sm',
      type: 'button',
      text: '⤓ Lưu & Tải về',
      onclick: async () => {
        if (!(await saveCfgFromInputs())) return;
        if (!syncCfg.gistId) { alert('Hãy nhập Gist ID để tải dữ liệu từ máy kia về.'); return; }
        pullBtn.disabled = true;
        statusLine.textContent = 'Đang tải kho mã hóa từ Gist...';
        await doPullSync(false, false);
        pullBtn.disabled = false;
        closeModal();
      }
    });

    const copyQuickBtn = el('button', {
      class: 'btn btn-secondary btn-sm' + (syncCfg && syncCfg.gistId ? '' : ' hidden'),
      type: 'button',
      text: '⧉ Copy mã nối máy 2',
      onclick: () => {
        if (!syncCfg || !syncCfg.gistId || !syncCfg.token) return;
        copySecret(`b1n-sync://${syncCfg.gistId}|${syncCfg.token}`, copyQuickBtn, true);
      }
    });

    const discBtn = el('button', {
      class: 'btn btn-danger btn-sm' + (syncCfg && syncCfg.token ? '' : ' hidden'),
      type: 'button',
      text: 'Ngắt Sync',
      onclick: async () => {
        if (!confirm('Ngắt kết nối đồng bộ trên thiết bị này? (Dữ liệu local vẫn giữ nguyên.)')) return;
        syncCfg = null;
        await kvDel('sync_cfg');
        updateSyncButtonUI('idle');
        closeModal();
        showStatus('Đã ngắt kết nối đồng bộ GitHub Gist.', false, false);
      }
    });

    wrap.appendChild(el('div', { class: 'row-wrap', style: 'justify-content:space-between;' }, [
      el('div', { class: 'row-wrap' }, [pushBtn, pullBtn, copyQuickBtn]),
      el('div', { class: 'row-wrap' }, [
        discBtn,
        el('button', { class: 'btn btn-secondary btn-sm', type: 'button', text: 'Đóng', onclick: closeModal })
      ])
    ]));

    openModal('Đồng bộ GitHub Private Gist', wrap);
  }

  $('syncBtn').addEventListener('click', openSyncModal);
  $('syncBtnLock').addEventListener('click', openSyncModal);

  // ---------- INIT ----------
  async function init() {
    const savedTheme = await kvGet('theme', 'dark');
    isLight = savedTheme === 'light';
    applyTheme();

    await detectBiometrics();
    await loadVaultFromStorage();
    await loadFaceIdConfig();
    updateLockView();

    const loadedHabits = await kvGet('habits', []);
    habits = Array.isArray(loadedHabits) ? loadedHabits : [];

    const loadedNotes = await kvGet('notes', []);
    notes = Array.isArray(loadedNotes) ? loadedNotes : [];

    const loadedSync = await kvGet('sync_cfg', null);
    if (loadedSync && loadedSync.token) {
      syncCfg = loadedSync;
      updateSyncButtonUI('idle');
      if (syncCfg.gistId && navigator.onLine) {
        doPullSync(true, true);
      }
    }

    if ('serviceWorker' in navigator && (location.protocol === 'https:' || location.hostname === 'localhost')) {
      navigator.serviceWorker.register('./sw.js').catch(() => { });
    }
  }

  init();
})();
