(function () {
  'use strict';

  const DB_NAME = 'b1n-everyday-db'; // Giữ nguyên tên DB để không mất dữ liệu local đã lưu
  const DB_VERSION = 1;
  const STORE_KV = 'kv';
  const AUTO_LOCK_MS = 5 * 60 * 1000;
  const HIDDEN_LOCK_MS = 30 * 1000;
  const CLIPBOARD_CLEAR_SEC = 15;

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

  function maskText(text) {
    if (!text) return '';
    if (text.length <= 2) return '•'.repeat(text.length);
    if (text.includes('@')) {
      const [u, dom] = text.split('@');
      return u.slice(0, Math.min(2, u.length)) + '•••@' + dom;
    }
    return text.slice(0, 2) + '••••' + text.slice(-1);
  }

  function evaluatePasswordStrength(pw) {
    if (!pw) return { score: 0, pct: 0, label: 'Chưa nhập', color: 'var(--border-subtle)' };
    let score = 0;
    if (pw.length >= 8) score++;
    if (pw.length >= 12) score++;
    if (pw.length >= 16) score++;
    if (/[a-z]/.test(pw) && /[A-Z]/.test(pw)) score++;
    if (/\d/.test(pw)) score++;
    if (/[^A-Za-z0-9]/.test(pw)) score++;
    if (score <= 2) return { score, pct: 25, label: 'Yếu', color: 'var(--danger)' };
    if (score <= 3) return { score, pct: 50, label: 'Trung bình', color: 'var(--warn)' };
    if (score <= 4) return { score, pct: 75, label: 'Mạnh', color: 'var(--ok)' };
    return { score, pct: 100, label: 'Rất mạnh', color: 'var(--ok)' };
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

  // ---------- Modal ----------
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

  // ---------- VAULT STATE ----------
  let vaultBytes = null;
  let vaultData = null;
  let masterPassword = null;
  let maskUsernames = true;
  let activeFilter = 'all';
  const revealedIds = new Set();
  let totpInterval = null;
  let totpUpdaters = [];
  let lastActivity = Date.now();
  let hiddenAt = 0;
  let failedAttempts = 0;
  let lockUntil = 0;

  function touchActivity() { lastActivity = Date.now(); }
  ['pointerdown', 'keydown', 'touchstart'].forEach((ev) => {
    document.addEventListener(ev, touchActivity, { passive: true });
  });

  // Khóa nhanh bằng phím Ctrl+L / Cmd+L
  document.addEventListener('keydown', (e) => {
    const k = (e.key || '').toLowerCase();
    if ((e.ctrlKey || e.metaKey) && k === 'l' && vaultData) {
      e.preventDefault();
      lockVault('Đã khóa nhanh bằng phím tắt.');
      return;
    }
    // Chặn F12, Ctrl+Shift+I/J/C, Ctrl+U (View Source)
    const isDevKey =
      e.key === 'F12' ||
      ((e.ctrlKey || e.metaKey) && e.shiftKey && (k === 'i' || k === 'j' || k === 'c')) ||
      ((e.ctrlKey || e.metaKey) && k === 'u');
    if (isDevKey) {
      e.preventDefault();
      e.stopPropagation();
      triggerAntiInspect();
    }
  }, true);

  // Chặn chuột phải (trừ ô input/textarea để vẫn dán mật khẩu/token được)
  document.addEventListener('contextmenu', (e) => {
    const tag = e.target && e.target.tagName ? e.target.tagName.toUpperCase() : '';
    if (tag !== 'INPUT' && tag !== 'TEXTAREA') {
      e.preventDefault();
    }
  });

  function triggerAntiInspect() {
    if (vaultData) lockVault('Phát hiện mở công cụ kiểm tra — Đã khóa kho ngay lập tức.');
    try {
      document.body.innerHTML = '<div style="display:flex;align-items:center;justify-content:center;min-height:100vh;background:#090909;color:#fff;font-family:system-ui,sans-serif;text-align:center;padding:20px;"><div><h2 style="margin:0 0 8px;">🔒 Đã khóa bảo vệ</h2><p style="color:#a3a3a3;font-size:13px;">Phát hiện mở công cụ kiểm tra (DevTools). Đóng DevTools và tải lại trang để tiếp tục.</p></div></div>';
      setTimeout(() => { location.replace('about:blank'); }, 900);
    } catch { }
  }

  // Phát hiện mở DevTools dạng dock trên máy tính (không kích hoạt nhầm trên iPhone/mobile)
  if (window.matchMedia && window.matchMedia('(pointer: fine)').matches) {
    setInterval(() => {
      const wDiff = window.outerWidth - window.innerWidth;
      const hDiff = window.outerHeight - window.innerHeight;
      if (wDiff > 170 || hDiff > 170) {
        triggerAntiInspect();
      }
    }, 1000);
  }

  // Tự khóa nếu chuyển app / tắt màn hình quá 30 giây
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) {
      hiddenAt = Date.now();
    } else if (vaultData && hiddenAt && (Date.now() - hiddenAt >= HIDDEN_LOCK_MS)) {
      lockVault('Đã tự động khóa khi ứng dụng chuyển nền.');
    }
  });

  setInterval(() => {
    if (vaultData && Date.now() - lastActivity >= AUTO_LOCK_MS) {
      lockVault('Đã tự động khóa sau 5 phút không hoạt động.');
    }
  }, 15000);

  function cryptoAvailable() {
    return !!(window.crypto && window.crypto.subtle);
  }

  // ---------- FACE ID / TOUCH ID ----------
  let biometricSupported = false;
  let faceIdConfig = null;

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
    $('faceIdUnlockBtn').classList.toggle('hidden', !canShowUnlock);

    const setupBtn = $('faceIdSetupBtn');
    setupBtn.classList.toggle('hidden', !biometricSupported || !cryptoAvailable());
    setupBtn.textContent = faceIdConfig ? 'Face ID: BẬT' : 'Face ID: Tắt';
    setupBtn.classList.toggle('btn-primary', !!faceIdConfig);
    setupBtn.classList.toggle('btn-secondary', !faceIdConfig);
  }

  async function encryptMasterForFaceId(pw, credIdBytes) {
    const key = await crypto.subtle.generateKey(
      { name: 'AES-GCM', length: 256 },
      false,
      ['encrypt', 'decrypt']
    );
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const encoded = new TextEncoder().encode(pw);
    try {
      const cipherBuf = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, encoded);
      const cfg = { credId: credIdBytes, key, iv, cipher: new Uint8Array(cipherBuf) };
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
        rp: { name: 'B1nTranPassword', id: location.hostname },
        user: { id: userId, name: 'b1n-vault', displayName: 'B1nTranPassword' },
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
          allowCredentials: [{ id: faceIdConfig.credId, type: 'public-key', transports: ['internal'] }],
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
      : 'Tạo mật khẩu chính để khởi tạo kho mới, hoặc tải từ GitHub Gist / nhập vault.dat.';
    if (!cryptoAvailable()) {
      $('lockMsg').textContent = '⚠ Trình duyệt đang ở HTTP. Hãy mở qua HTTPS (GitHub Pages) để bật mã hóa AES-256.';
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
      triggerLockShake();
      return;
    }

    const hasExisting = vaultBytes && vaultBytes.length > 0;
    if (!hasExisting) {
      const confirmPw = $('confirmPwInput').value;
      if (pw.length < 4) {
        msgEl.textContent = 'Mật khẩu chính nên dài ít nhất 4 ký tự.';
        msgEl.classList.add('err');
        return;
      }
      if (pw !== confirmPw) {
        msgEl.textContent = 'Mật khẩu xác nhận không khớp.';
        msgEl.classList.add('err');
        triggerLockShake();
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

    if (Date.now() < lockUntil) {
      const waitSec = Math.ceil((lockUntil - Date.now()) / 1000);
      msgEl.textContent = `Quá nhiều lần nhập sai. Vui lòng thử lại sau ${waitSec}s.`;
      msgEl.classList.add('err');
      triggerLockShake();
      return;
    }

    $('unlockBtn').disabled = true;
    msgEl.textContent = 'Đang giải mã (PBKDF2-SHA256)...';
    try {
      const decoded = await VaultCrypto.decryptVault(vaultBytes, pw);
      failedAttempts = 0;
      lockUntil = 0;
      vaultData = decoded;
      masterPassword = pw;
      openVaultView();
    } catch (err) {
      failedAttempts++;
      if (failedAttempts >= 3) {
        const delaySec = Math.min(60, 5 * Math.pow(2, failedAttempts - 3));
        lockUntil = Date.now() + delaySec * 1000;
        msgEl.textContent = `Sai mật khẩu (${failedAttempts} lần). Tạm khóa ${delaySec}s để chống dò mật khẩu.`;
      } else {
        msgEl.textContent = err.message || 'Sai mật khẩu chính.';
      }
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
    if (!confirm('Xóa kho hiện tại trên trình duyệt này? Hãy chắc chắn bạn đã sao lưu vault.dat hoặc đã đồng bộ Gist!')) return;
    await kvDel('vault_pvlt');
    await clearFaceIdConfig();
    vaultBytes = null;
    lockVault('Đã xóa kho cũ. Bạn có thể tạo mới, tải từ Gist hoặc nhập vault.dat.');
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
        alert('File không phải định dạng chuẩn B1nTranPassword (PVLT).');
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
      await saveVaultToStorage(true);
      const blob = new Blob([vaultBytes], { type: 'application/octet-stream' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'vault.dat';
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
      showStatus('Đã xuất file vault.dat (mở trực tiếp được trên B1n Password Windows).', false, false);
    } catch (err) {
      alert('Lỗi xuất file: ' + err.message);
    }
  });

  // Search, Filter & Mask toggle
  $('vaultSearch').addEventListener('input', renderAccounts);
  $('toggleMaskBtn').addEventListener('click', () => {
    maskUsernames = !maskUsernames;
    $('toggleMaskBtn').textContent = maskUsernames ? 'Hiện TK' : 'Ẩn TK';
    renderAccounts();
  });

  document.querySelectorAll('.filter-pill').forEach((btn) => {
    btn.addEventListener('click', () => {
      activeFilter = btn.dataset.filter || 'all';
      document.querySelectorAll('.filter-pill').forEach((b) => b.classList.toggle('active', b === btn));
      renderAccounts();
    });
  });

  async function refreshTotpDisplay() {
    if (!totpUpdaters.length) return;
    const rem = TotpHelper.getRemainingSeconds(30);
    for (const fn of totpUpdaters) await fn(rem);
  }

  function renderAccounts() {
    const list = $('accountList');
    list.innerHTML = '';
    totpUpdaters = [];
    clearInterval(totpInterval);
    totpInterval = null;

    if (!vaultData) return;
    const all = vaultData.Accounts || [];
    $('cntAll').textContent = String(all.length);
    $('cnt2fa').textContent = String(all.filter((a) => !!a.TotpSecret).length);
    $('cntPwd').textContent = String(all.filter((a) => !!a.Password).length);

    const q = $('vaultSearch').value.trim().toLowerCase();
    const accounts = all.filter((a) => {
      if (activeFilter === '2fa' && !a.TotpSecret) return false;
      if (activeFilter === 'pwd' && !a.Password) return false;
      if (!q) return true;
      return [a.Title, a.Username, a.Note].some((s) => String(s || '').toLowerCase().includes(q));
    });

    if (!accounts.length) {
      list.appendChild(el('div', {
        class: 'empty-state',
        text: all.length
          ? 'Không tìm thấy tài khoản khớp bộ lọc / từ khóa.'
          : 'Kho đang trống. Bấm "+ Thêm TK", "+ Nhập 2FA", hoặc "☁ Sync" để tải từ Gist.'
      }));
      return;
    }

    let idx = 0;
    for (const acc of accounts) {
      const card = el('div', { class: 'card card-anim', style: `animation-delay:${Math.min(idx++ * 28, 210)}ms;` });

      card.appendChild(el('div', { class: 'row-between' }, [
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
      ]));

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

      if (acc.TotpSecret) {
        const codeEl = el('span', { class: 'totp-code', text: '--- ---' });
        const badgeEl = el('span', { class: 'totp-badge', text: '30s' });
        const barFill = el('div', { class: 'totp-bar-fill', style: 'width:100%;' });
        const copy2FaBtn = el('button', { class: 'btn btn-primary btn-sm', type: 'button', text: 'Copy 2FA' });
        let latestRaw = '';
        copy2FaBtn.addEventListener('click', () => copySecret(latestRaw, copy2FaBtn, true));

        card.appendChild(el('div', { class: 'acc-row', style: 'flex-direction:column;align-items:stretch;gap:0;' }, [
          el('div', { class: 'row-between' }, [
            el('div', { class: 'acc-meta' }, [
              el('div', { class: 'acc-lbl', text: 'Mã 2FA (TOTP)' }),
              el('div', { class: 'row', style: 'gap:8px;margin-top:2px;' }, [codeEl, badgeEl])
            ]),
            copy2FaBtn
          ]),
          el('div', { class: 'totp-bar-track' }, [barFill])
        ]));

        totpUpdaters.push(async (rem) => {
          try {
            const raw = await TotpHelper.generateCode(acc.TotpSecret);
            latestRaw = raw;
            codeEl.textContent = TotpHelper.formatCode(raw);
            badgeEl.textContent = `${rem}s`;
            const low = rem <= 5;
            badgeEl.classList.toggle('low', low);
            barFill.classList.toggle('low', low);
            barFill.style.width = `${Math.round((rem / 30) * 100)}%`;
          } catch {
            codeEl.textContent = 'Lỗi key';
          }
        });
      }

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

  // Add / Edit Account Modal (with live Password Strength Meter & Length Slider)
  function openAccountModal(existing = null) {
    const isEdit = !!existing;
    const form = el('form');

    const titleIn = el('input', { class: 'input', type: 'text', placeholder: 'VD: Google, GitHub, Facebook...', value: existing ? (existing.Title || '') : '' });
    const userIn = el('input', { class: 'input', type: 'text', placeholder: 'Email / số điện thoại / username', value: existing ? (existing.Username || '') : '' });
    const pwIn = el('input', { class: 'input grow', type: 'password', placeholder: 'Mật khẩu tài khoản', value: existing ? (existing.Password || '') : '' });
    const lenSlider = el('input', { type: 'range', min: '12', max: '32', value: '18', style: 'width:90px;accent-color:var(--primary-bg);' });
    const lenLabel = el('span', { text: '18 ký tự', style: 'font-size:11px;color:var(--text-secondary);min-width:52px;' });
    const strFill = el('div', { class: 'strength-fill' });
    const strLabel = el('span', { text: 'Độ mạnh: Chưa nhập' });

    function updateStrength() {
      const st = evaluatePasswordStrength(pwIn.value);
      strFill.style.width = st.pct + '%';
      strFill.style.backgroundColor = st.color;
      strLabel.textContent = `Độ mạnh: ${st.label}` + (pwIn.value ? ` (${pwIn.value.length} ký tự)` : '');
    }
    pwIn.addEventListener('input', updateStrength);
    lenSlider.addEventListener('input', () => { lenLabel.textContent = lenSlider.value + ' ký tự'; });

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
      text: '⚡ Tạo MK',
      onclick: () => {
        pwIn.value = VaultCrypto.generateStrongPassword(parseInt(lenSlider.value, 10) || 18);
        pwIn.type = 'text';
        eyeBtn.textContent = 'Ẩn';
        updateStrength();
      }
    });

    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tên dịch vụ / ứng dụng *' }), titleIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Tài khoản / Email' }), userIn]));
    form.appendChild(el('div', { class: 'field' }, [
      el('label', { class: 'field-label', text: 'Mật khẩu' }),
      el('div', { class: 'row', style: 'gap:6px;' }, [pwIn, eyeBtn, genBtn]),
      el('div', { class: 'strength-wrap' }, [
        el('div', { class: 'strength-track' }, [strFill]),
        el('div', { class: 'strength-meta' }, [
          strLabel,
          el('div', { class: 'row', style: 'gap:6px;' }, [lenSlider, lenLabel])
        ])
      ])
    ]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Khóa 2FA (Tùy chọn)' }), totpIn]));
    form.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Ghi chú' }), noteIn]));

    form.appendChild(el('div', { class: 'row', style: 'justify-content:flex-end;margin-top:8px;' }, [
      el('button', { class: 'btn btn-secondary', type: 'button', text: 'Hủy', onclick: closeModal }),
      el('button', { class: 'btn btn-primary', type: 'submit', text: 'Lưu & Mã hóa' })
    ]));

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

    updateStrength();
    openModal(isEdit ? 'Sửa tài khoản' : 'Thêm tài khoản mới', form);
  }

  $('addAccBtn').addEventListener('click', () => openAccountModal(null));

  // Import Google Authenticator Modal
  $('import2FaBtn').addEventListener('click', () => {
    const form = el('form');
    form.appendChild(el('div', {
      class: 'hint',
      text: 'Hỗ trợ: link Google Authenticator Export (otpauth-migration://offline?data=...), link otpauth://totp/..., hoặc chuỗi khóa Base32.'
    }));
    const inArea = el('textarea', { class: 'textarea', placeholder: 'Dán link otpauth-migration:// hoặc khóa Base32 vào đây...' });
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

  // ---------- GITHUB PRIVATE GIST SYNC ----------
  let syncCfg = null;
  let autoPushTimer = null;
  let syncBusy = false;

  function updateSyncButtonUI(state = 'idle') {
    const btn = $('syncBtn');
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
      vault_pvlt_b64: vaultBytes && vaultBytes.length ? VaultCrypto.uint8ToBase64(vaultBytes) : ''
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
    if (remote.updatedAt) {
      await kvSet('local_updated_at', remote.updatedAt);
    }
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
    if (!silent) showStatus('✓ Đã tải kho mật khẩu mới nhất từ GitHub Gist!', true, false);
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
      if (syncCfg.gistId) res = await GistSync.pushGist(syncCfg.token, syncCfg.gistId, payload);
      else {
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
        if (hasLocalVault && localTs && remote.updatedAt && remote.updatedAt <= localTs) return;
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
      href: 'https://github.com/settings/tokens/new?scopes=gist&description=B1nTranPassword-Sync',
      target: '_blank',
      rel: 'noopener noreferrer',
      style: 'color:var(--text-primary);text-decoration:underline;',
      text: 'Tạo Token tại đây ↗'
    }));
    wrap.appendChild(hint);

    const quickIn = el('input', { class: 'input grow', type: 'password', placeholder: 'Dán mã nối nhanh b1n-sync://...' });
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
      el('label', { class: 'field-label', text: 'Nối nhanh thiết bị thứ 2 (PC ↔ iPhone)' }),
      el('div', { class: 'row', style: 'gap:6px;' }, [quickIn, applyQuickBtn])
    ]));

    const tokenIn = el('input', { class: 'input', type: 'password', autocomplete: 'off', placeholder: 'ghp_... (Token chỉ có quyền gist)', value: syncCfg ? (syncCfg.token || '') : '' });
    const gistIn = el('input', { class: 'input', type: 'text', autocomplete: 'off', placeholder: 'Để trống ở máy 1 hoặc dán Gist ID', value: syncCfg ? (syncCfg.gistId || '') : '' });
    const autoCheck = el('input', { type: 'checkbox' });
    autoCheck.checked = syncCfg ? !!syncCfg.autoPush : true;

    wrap.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'GitHub Token (quyền gist) *' }), tokenIn]));
    wrap.appendChild(el('div', { class: 'field' }, [el('label', { class: 'field-label', text: 'Gist ID' }), gistIn]));
    wrap.appendChild(el('label', { class: 'row', style: 'font-size:12.5px;margin-bottom:12px;cursor:pointer;' }, [
      autoCheck,
      el('span', { text: 'Tự động đẩy lên Gist mỗi khi thêm/sửa tài khoản' })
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
      syncCfg = { token, gistId, autoPush: autoCheck.checked, lastSync: syncCfg ? syncCfg.lastSync : '' };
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
        statusLine.textContent = syncCfg.gistId ? 'Đang đẩy kho lên Gist...' : 'Đang tạo Secret Gist mới...';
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
        if (!syncCfg.gistId) { alert('Hãy nhập Gist ID để tải dữ liệu về.'); return; }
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
