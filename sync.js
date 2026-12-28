/**
 * B1n GistSync — Zero-Knowledge Sync via GitHub Secret (Private) Gist
 * - Vault is ALREADY encrypted (PVLT: AES-256-CBC + HMAC-SHA256) before upload.
 * - Token only needs the "gist" scope and stays strictly local in IndexedDB.
 */
(function (global) {
  'use strict';

  const API_BASE = 'https://api.github.com/gists';
  const SYNC_FILENAME = 'b1n-everyday-sync.json';

  function headers(token) {
    return {
      'Accept': 'application/vnd.github+json',
      'Authorization': 'Bearer ' + token.trim(),
      'Content-Type': 'application/json'
    };
  }

  async function apiError(resp) {
    let detail = '';
    try {
      const j = await resp.json();
      detail = j && j.message ? j.message : '';
    } catch { }
    if (resp.status === 401) return new Error('Token GitHub không hợp lệ hoặc đã hết hạn.');
    if (resp.status === 403) return new Error('Token thiếu quyền "gist" hoặc bị giới hạn tốc độ.');
    if (resp.status === 404) return new Error('Không tìm thấy Gist ID này (hoặc Token không có quyền truy cập).');
    return new Error(`Lỗi GitHub API (${resp.status})${detail ? ': ' + detail : ''}`);
  }

  /**
   * Create a new Secret (private) Gist containing the sync payload.
   * Returns { gistId, updatedAt }.
   */
  async function createGist(token, payloadObj) {
    const content = JSON.stringify(payloadObj);
    const resp = await fetch(API_BASE, {
      method: 'POST',
      headers: headers(token),
      body: JSON.stringify({
        description: 'B1n Everyday Encrypted Sync (Zero-Knowledge PVLT)',
        public: false,
        files: {
          [SYNC_FILENAME]: { content }
        }
      })
    });
    if (!resp.ok) throw await apiError(resp);
    const data = await resp.json();
    return {
      gistId: data.id,
      updatedAt: data.updated_at || payloadObj.updatedAt
    };
  }

  /**
   * Update an existing Secret Gist with new payload.
   */
  async function pushGist(token, gistId, payloadObj) {
    const content = JSON.stringify(payloadObj);
    const resp = await fetch(`${API_BASE}/${encodeURIComponent(gistId.trim())}`, {
      method: 'PATCH',
      headers: headers(token),
      body: JSON.stringify({
        files: {
          [SYNC_FILENAME]: { content }
        }
      })
    });
    if (!resp.ok) throw await apiError(resp);
    const data = await resp.json();
    return {
      gistId: data.id,
      updatedAt: data.updated_at || payloadObj.updatedAt
    };
  }

  /**
   * Pull sync payload from an existing Secret Gist.
   */
  async function pullGist(token, gistId) {
    const resp = await fetch(`${API_BASE}/${encodeURIComponent(gistId.trim())}`, {
      method: 'GET',
      headers: headers(token),
      cache: 'no-store'
    });
    if (!resp.ok) throw await apiError(resp);
    const data = await resp.json();
    const file = data.files && data.files[SYNC_FILENAME];
    if (!file) {
      throw new Error(`Gist này chưa có file "${SYNC_FILENAME}".`);
    }
    let raw = file.content;
    if (file.truncated && file.raw_url) {
      const r2 = await fetch(file.raw_url, { cache: 'no-store' });
      if (!r2.ok) throw new Error('Không thể tải nội dung đầy đủ từ Gist.');
      raw = await r2.text();
    }
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object') {
      throw new Error('Dữ liệu đồng bộ trong Gist không hợp lệ.');
    }
    return parsed;
  }

  /**
   * Parse quick-connect string: "GIST_ID|TOKEN" or "b1n-sync://GIST_ID|TOKEN"
   */
  function parseQuickString(str) {
    const cleaned = String(str || '').trim().replace(/^b1n-sync:\/\//i, '');
    const sep = cleaned.indexOf('|');
    if (sep <= 0) return null;
    const gistId = cleaned.slice(0, sep).trim();
    const token = cleaned.slice(sep + 1).trim();
    if (!gistId || !token) return null;
    return { gistId, token };
  }

  global.GistSync = {
    createGist,
    pushGist,
    pullGist,
    parseQuickString
  };
})(window);
