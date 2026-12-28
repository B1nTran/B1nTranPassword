/**
 * B1n VaultCrypto (Web Crypto API) — PVLT v2 (OWASP 600,000 PBKDF2 iterations + Random Padding)
 * 100% byte-for-byte compatible with B1n Password (.NET VaultCrypto.cs)
 * Format: "PVLT" (4B) | Version (1B: 0x01=200k, 0x02=600k+pad) | Salt (32B) | IV (16B) | AES-256-CBC (PKCS7) | HMAC-SHA256 (32B)
 */
(function (global) {
  'use strict';

  const MAGIC = new Uint8Array([0x50, 0x56, 0x4C, 0x54]); // "PVLT"
  const VERSION_V1 = 0x01;
  const VERSION_V2 = 0x02;
  const SALT_SIZE = 32;
  const IV_SIZE = 16;
  const KEY_SIZE = 32;
  const MAC_KEY_SIZE = 32;
  const MAC_SIZE = 32;
  const ITER_V1 = 200000;
  const ITER_V2 = 600000;

  const textEncoder = new TextEncoder();
  const textDecoder = new TextDecoder('utf-8');

  function constantTimeEquals(a, b) {
    if (!a || !b || a.length !== b.length) return false;
    let diff = 0;
    for (let i = 0; i < a.length; i++) diff |= a[i] ^ b[i];
    return diff === 0;
  }

  function randomBytes(length) {
    const out = new Uint8Array(length);
    crypto.getRandomValues(out);
    return out;
  }

  function randomPaddingString() {
    // 256..768 bytes of random base64 noise to hide exact vault size & entry count
    const len = 192 + nextInt(384);
    return uint8ToBase64(randomBytes(len));
  }

  async function deriveKeyMaterial(password, salt, iterations, outputBytes) {
    const pwBytes = textEncoder.encode(password);
    try {
      const baseKey = await crypto.subtle.importKey(
        'raw',
        pwBytes,
        { name: 'PBKDF2' },
        false,
        ['deriveBits']
      );
      const bits = await crypto.subtle.deriveBits(
        { name: 'PBKDF2', salt, iterations, hash: 'SHA-256' },
        baseKey,
        outputBytes * 8
      );
      return new Uint8Array(bits);
    } finally {
      pwBytes.fill(0);
    }
  }

  function serializeVault(data) {
    const accounts = Array.isArray(data && data.Accounts) ? data.Accounts : [];
    const normalized = accounts.map((acc) => {
      const obj = {
        Id: acc.Id || '',
        Title: acc.Title || '',
        Username: acc.Username || '',
        Password: acc.Password || '',
        Note: acc.Note || '',
        UpdatedAt: acc.UpdatedAt || ''
      };
      if (acc.TotpSecret) obj.TotpSecret = acc.TotpSecret;
      return obj;
    });
    return textEncoder.encode(JSON.stringify({
      Accounts: normalized,
      Padding: randomPaddingString()
    }));
  }

  function deserializeVault(bytes) {
    const json = textDecoder.decode(bytes);
    const parsed = JSON.parse(json);
    if (!parsed || typeof parsed !== 'object') return { Accounts: [] };
    if (!Array.isArray(parsed.Accounts)) parsed.Accounts = [];
    return { Accounts: parsed.Accounts };
  }

  async function encryptVault(data, masterPassword) {
    const plaintext = serializeVault(data);
    const salt = randomBytes(SALT_SIZE);
    const iv = randomBytes(IV_SIZE);
    const keyMaterial = await deriveKeyMaterial(
      masterPassword,
      salt,
      ITER_V2,
      KEY_SIZE + MAC_KEY_SIZE
    );
    const encKeyBytes = keyMaterial.slice(0, KEY_SIZE);
    const macKeyBytes = keyMaterial.slice(KEY_SIZE, KEY_SIZE + MAC_KEY_SIZE);

    try {
      const encKey = await crypto.subtle.importKey(
        'raw',
        encKeyBytes,
        { name: 'AES-CBC' },
        false,
        ['encrypt']
      );
      const cipherBuf = await crypto.subtle.encrypt(
        { name: 'AES-CBC', iv },
        encKey,
        plaintext
      );
      const ciphertext = new Uint8Array(cipherBuf);

      const headerAndBodyLen = MAGIC.length + 1 + SALT_SIZE + IV_SIZE + ciphertext.length;
      const payload = new Uint8Array(headerAndBodyLen + MAC_SIZE);
      let pos = 0;
      payload.set(MAGIC, pos); pos += MAGIC.length;
      payload[pos++] = VERSION_V2;
      payload.set(salt, pos); pos += SALT_SIZE;
      payload.set(iv, pos); pos += IV_SIZE;
      payload.set(ciphertext, pos); pos += ciphertext.length;

      const macKey = await crypto.subtle.importKey(
        'raw',
        macKeyBytes,
        { name: 'HMAC', hash: 'SHA-256' },
        false,
        ['sign']
      );
      const macBuf = await crypto.subtle.sign('HMAC', macKey, payload.subarray(0, headerAndBodyLen));
      payload.set(new Uint8Array(macBuf), pos);
      return payload;
    } finally {
      plaintext.fill(0);
      keyMaterial.fill(0);
      encKeyBytes.fill(0);
      macKeyBytes.fill(0);
    }
  }

  async function decryptVault(payloadInput, masterPassword) {
    const payload = payloadInput instanceof Uint8Array ? payloadInput : new Uint8Array(payloadInput);
    const minLength = MAGIC.length + 1 + SALT_SIZE + IV_SIZE + 16 + MAC_SIZE;
    if (payload.length < minLength) {
      throw new Error('File dữ liệu không hợp lệ hoặc đã bị hỏng.');
    }

    for (let i = 0; i < MAGIC.length; i++) {
      if (payload[i] !== MAGIC[i]) {
        throw new Error('Định dạng file vault không hợp lệ (không phải PVLT).');
      }
    }
    const ver = payload[MAGIC.length];
    let iterations;
    if (ver === VERSION_V1) iterations = ITER_V1;
    else if (ver === VERSION_V2) iterations = ITER_V2;
    else throw new Error('Phiên bản file vault không được hỗ trợ.');

    let pos = MAGIC.length + 1;
    const salt = payload.slice(pos, pos + SALT_SIZE); pos += SALT_SIZE;
    const iv = payload.slice(pos, pos + IV_SIZE); pos += IV_SIZE;
    const headerAndBodyLen = payload.length - MAC_SIZE;
    const ciphertext = payload.slice(pos, headerAndBodyLen);
    const storedMac = payload.slice(headerAndBodyLen);

    const keyMaterial = await deriveKeyMaterial(
      masterPassword,
      salt,
      iterations,
      KEY_SIZE + MAC_KEY_SIZE
    );
    const encKeyBytes = keyMaterial.slice(0, KEY_SIZE);
    const macKeyBytes = keyMaterial.slice(KEY_SIZE, KEY_SIZE + MAC_KEY_SIZE);

    try {
      const macKey = await crypto.subtle.importKey(
        'raw',
        macKeyBytes,
        { name: 'HMAC', hash: 'SHA-256' },
        false,
        ['sign']
      );
      const computedBuf = await crypto.subtle.sign('HMAC', macKey, payload.subarray(0, headerAndBodyLen));
      if (!constantTimeEquals(storedMac, new Uint8Array(computedBuf))) {
        throw new Error('Sai mật khẩu chính hoặc dữ liệu đã bị chỉnh sửa.');
      }

      const encKey = await crypto.subtle.importKey(
        'raw',
        encKeyBytes,
        { name: 'AES-CBC' },
        false,
        ['decrypt']
      );
      const plainBuf = await crypto.subtle.decrypt(
        { name: 'AES-CBC', iv },
        encKey,
        ciphertext
      );
      const plaintext = new Uint8Array(plainBuf);
      try {
        return deserializeVault(plaintext);
      } finally {
        plaintext.fill(0);
      }
    } finally {
      keyMaterial.fill(0);
      encKeyBytes.fill(0);
      macKeyBytes.fill(0);
    }
  }

  function nextInt(maxExclusive) {
    const buf = new Uint32Array(1);
    const limit = 0x100000000 - (0x100000000 % maxExclusive);
    let val;
    do {
      crypto.getRandomValues(buf);
      val = buf[0];
    } while (val >= limit);
    return val % maxExclusive;
  }

  function generateStrongPassword(length = 18) {
    const upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ';
    const lower = 'abcdefghijkmnopqrstuvwxyz';
    const digits = '23456789';
    const symbols = '!@#$%^&*()-_=+[]{}';
    const all = upper + lower + digits + symbols;
    const len = Math.max(8, length | 0);
    const chars = new Array(len);

    chars[0] = upper[nextInt(upper.length)];
    chars[1] = lower[nextInt(lower.length)];
    chars[2] = digits[nextInt(digits.length)];
    chars[3] = symbols[nextInt(symbols.length)];
    for (let i = 4; i < len; i++) {
      chars[i] = all[nextInt(all.length)];
    }
    for (let i = len - 1; i > 0; i--) {
      const j = nextInt(i + 1);
      const tmp = chars[i];
      chars[i] = chars[j];
      chars[j] = tmp;
    }
    return chars.join('');
  }

  function uint8ToBase64(bytes) {
    let bin = '';
    const chunk = 0x8000;
    for (let i = 0; i < bytes.length; i += chunk) {
      bin += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
    }
    return btoa(bin);
  }

  function base64ToUint8(b64) {
    const bin = atob(b64);
    const out = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
    return out;
  }

  global.VaultCrypto = {
    encryptVault,
    decryptVault,
    generateStrongPassword,
    uint8ToBase64,
    base64ToUint8
  };
})(window);
