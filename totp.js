/**
 * B1n TotpHelper (Web Crypto API)
 * Pure JS RFC 6238 TOTP generator + Google Authenticator otpauth-migration:// Protobuf decoder.
 * Compatible with B1n Password TotpHelper.cs.
 */
(function (global) {
  'use strict';

  const BASE32 = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  const textDecoder = new TextDecoder('utf-8');
  const keyCache = new Map();

  function cleanBase32(input) {
    if (!input) return '';
    const up = String(input).toUpperCase();
    let out = '';
    for (let i = 0; i < up.length; i++) {
      const ch = up[i];
      if (BASE32.indexOf(ch) >= 0) out += ch;
    }
    return out;
  }

  function base32Decode(input) {
    const cleaned = cleanBase32(input);
    if (!cleaned.length) return new Uint8Array(0);
    const out = new Uint8Array(Math.floor((cleaned.length * 5) / 8));
    let buffer = 0;
    let bits = 0;
    let idx = 0;
    for (let i = 0; i < cleaned.length; i++) {
      const val = BASE32.indexOf(cleaned[i]);
      if (val < 0) continue;
      buffer = (buffer << 5) | val;
      bits += 5;
      if (bits >= 8) {
        bits -= 8;
        if (idx < out.length) out[idx++] = (buffer >>> bits) & 0xFF;
      }
    }
    return out;
  }

  function base32Encode(bytes) {
    if (!bytes || !bytes.length) return '';
    let out = '';
    let buffer = 0;
    let bits = 0;
    for (let i = 0; i < bytes.length; i++) {
      buffer = (buffer << 8) | bytes[i];
      bits += 8;
      while (bits >= 5) {
        bits -= 5;
        out += BASE32[(buffer >>> bits) & 0x1F];
      }
    }
    if (bits > 0) {
      out += BASE32[(buffer << (5 - bits)) & 0x1F];
    }
    return out;
  }

  function getRemainingSeconds(periodSeconds = 30) {
    const unixSeconds = Math.floor(Date.now() / 1000);
    return periodSeconds - (unixSeconds % periodSeconds);
  }

  async function getHmacKey(cleanedSecret) {
    if (keyCache.has(cleanedSecret)) return keyCache.get(cleanedSecret);
    const keyBytes = base32Decode(cleanedSecret);
    if (!keyBytes.length) return null;
    const key = await crypto.subtle.importKey(
      'raw',
      keyBytes,
      { name: 'HMAC', hash: 'SHA-1' },
      false,
      ['sign']
    );
    keyBytes.fill(0);
    keyCache.set(cleanedSecret, key);
    return key;
  }

  async function generateCode(base32Secret, digits = 6, periodSeconds = 30) {
    const cleaned = cleanBase32(base32Secret);
    if (!cleaned) return '';
    const key = await getHmacKey(cleaned);
    if (!key) return '';

    const unixSeconds = Math.floor(Date.now() / 1000);
    let counter = Math.floor(unixSeconds / periodSeconds);
    const counterBytes = new Uint8Array(8);
    for (let i = 7; i >= 0; i--) {
      counterBytes[i] = counter & 0xFF;
      counter = Math.floor(counter / 256);
    }

    const sig = new Uint8Array(await crypto.subtle.sign('HMAC', key, counterBytes));
    const offset = sig[sig.length - 1] & 0x0F;
    const binary =
      ((sig[offset] & 0x7F) << 24) |
      ((sig[offset + 1] & 0xFF) << 16) |
      ((sig[offset + 2] & 0xFF) << 8) |
      (sig[offset + 3] & 0xFF);
    const mod = Math.pow(10, digits);
    return String(binary % mod).padStart(digits, '0');
  }

  function clearKeyCache() {
    keyCache.clear();
  }

  function formatCode(code) {
    if (!code || code.length !== 6) return code || '';
    return code.slice(0, 3) + ' ' + code.slice(3, 6);
  }

  function extractQueryParam(uri, paramName) {
    const qIdx = uri.indexOf('?');
    if (qIdx < 0 || qIdx + 1 >= uri.length) return null;
    const parts = uri.slice(qIdx + 1).split('&');
    const lowerTarget = paramName.toLowerCase();
    for (const part of parts) {
      const eq = part.indexOf('=');
      if (eq > 0 && part.slice(0, eq).toLowerCase() === lowerTarget) {
        return part.slice(eq + 1);
      }
    }
    return null;
  }

  function readVarint(data, state) {
    let result = 0;
    let multiplier = 1;
    while (state.pos < data.length) {
      const b = data[state.pos++];
      result += (b & 0x7F) * multiplier;
      if ((b & 0x80) === 0) break;
      multiplier *= 128;
    }
    return result;
  }

  function skipField(data, state, wireType) {
    if (wireType === 0) readVarint(data, state);
    else if (wireType === 1) state.pos += 8;
    else if (wireType === 2) state.pos += readVarint(data, state);
    else if (wireType === 5) state.pos += 4;
    else state.pos = data.length;
  }

  function decodeOtpParameters(data, start, length) {
    const state = { pos: start };
    const end = start + length;
    let secret = null;
    let name = '';
    let issuer = '';

    while (state.pos < end) {
      const tag = readVarint(data, state);
      const fieldNum = Math.floor(tag / 8);
      const wireType = tag & 0x07;
      if (wireType === 2) {
        const len = readVarint(data, state);
        if (state.pos + len > end) break;
        const slice = data.subarray(state.pos, state.pos + len);
        if (fieldNum === 1) secret = slice.slice();
        else if (fieldNum === 2) name = textDecoder.decode(slice);
        else if (fieldNum === 3) issuer = textDecoder.decode(slice);
        state.pos += len;
      } else {
        skipField(data, state, wireType);
      }
    }

    if (!secret || !secret.length) return null;
    let title = issuer;
    let user = name;
    const colon = name.indexOf(':');
    if (colon > 0) {
      if (!title) title = name.slice(0, colon).trim();
      user = name.slice(colon + 1).trim();
    }
    if (!title) title = user || 'Google Authenticator';

    return {
      Title: title,
      Username: user,
      SecretBase32: base32Encode(secret)
    };
  }

  function decodeMigrationPayload(data) {
    const results = [];
    const state = { pos: 0 };
    while (state.pos < data.length) {
      const tag = readVarint(data, state);
      const fieldNum = Math.floor(tag / 8);
      const wireType = tag & 0x07;
      if (fieldNum === 1 && wireType === 2) {
        const len = readVarint(data, state);
        if (state.pos + len > data.length) break;
        const item = decodeOtpParameters(data, state.pos, len);
        if (item && item.SecretBase32) results.push(item);
        state.pos += len;
      } else {
        skipField(data, state, wireType);
      }
    }
    return results;
  }

  function parseInput(rawInput) {
    const trimmed = String(rawInput || '').trim();
    if (!trimmed) return [];

    if (/^otpauth-migration:\/\//i.test(trimmed)) {
      const dataParam = extractQueryParam(trimmed, 'data');
      if (!dataParam) throw new Error('Link otpauth-migration không chứa tham số data.');
      const unescaped = decodeURIComponent(dataParam).replace(/ /g, '+');
      const bin = atob(unescaped);
      const bytes = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      return decodeMigrationPayload(bytes);
    }

    if (/^otpauth:\/\//i.test(trimmed)) {
      const url = new URL(trimmed);
      const secret = cleanBase32(extractQueryParam(trimmed, 'secret'));
      if (!secret) throw new Error('Link otpauth:// không chứa mã secret.');
      const issuer = decodeURIComponent(extractQueryParam(trimmed, 'issuer') || '');
      const label = decodeURIComponent(url.pathname.replace(/^\/+/, ''));
      let title = issuer;
      let user = label;
      const colonIdx = label.indexOf(':');
      if (colonIdx > 0) {
        if (!title) title = label.slice(0, colonIdx).trim();
        user = label.slice(colonIdx + 1).trim();
      }
      if (!title) title = user || 'Tài khoản 2FA';
      return [{ Title: title, Username: user, SecretBase32: secret }];
    }

    const clean = cleanBase32(trimmed);
    if (clean.length < 8) {
      throw new Error('Mã khóa 2FA không hợp lệ (cần otpauth-migration://, otpauth:// hoặc chuỗi Base32 >= 8 ký tự).');
    }
    return [{ Title: 'Tài khoản 2FA', Username: '', SecretBase32: clean }];
  }

  global.TotpHelper = {
    cleanBase32,
    getRemainingSeconds,
    generateCode,
    formatCode,
    parseInput,
    clearKeyCache
  };
})(window);
