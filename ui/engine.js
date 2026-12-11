(() => {
  'use strict';

  const isWebView2 = Boolean(window.chrome && window.chrome.webview);

  const I18N = {
    es: {
      lock: 'Bloquear',
      sleep: 'Suspender',
      restart: 'Reiniciar',
      shutdown: 'Apagar',
      confirmRestart: '¿Confirmar reinicio?',
      confirmShutdown: '¿Confirmar apagado?',
      unlockHint: 'Enter o clic para volver',
      showControls: 'Mostrar controles (V)',
      themesTitle: 'Temas',
      online: 'Conectado',
      offline: 'Sin conexión',
      browserPreview: 'Vista previa (navegador)',
      particles: 'Partículas',
      visualOn: 'Modo solo visual activado (pulsa V para volver)',
      visualOff: 'Controles restaurados'
    },
    en: {
      lock: 'Lock',
      sleep: 'Sleep',
      restart: 'Restart',
      shutdown: 'Shutdown',
      confirmRestart: 'Confirm restart?',
      confirmShutdown: 'Confirm shutdown?',
      unlockHint: 'Press Enter or click to return',
      showControls: 'Show controls (V)',
      themesTitle: 'Themes',
      online: 'Online',
      offline: 'Offline',
      browserPreview: 'Browser preview mode',
      particles: 'Particles',
      visualOn: 'Visual-only mode enabled (press V to restore)',
      visualOff: 'Controls restored'
    }
  };

  const state = {
    config: {
      activeTheme: 'overgrown-window',
      visualOnly: false,
      clock24h: true,
      showSeconds: false,
      showSystemStatus: true,
      showMedia: true,
      enableParticles: true,
      enableParallax: true,
      username: '',
      language: 'es'
    },
    themes: [],
    currentTheme: null,
    system: {
      username: 'USER',
      batteryPercent: null,
      batteryCharging: false,
      networkOnline: navigator.onLine,
      networkName: '',
      mediaTitle: ''
    },
    confirmAction: null,
    confirmTimer: null,
    toastTimer: null,
    cursorTimer: null
  };

  const els = {
    body: document.body,
    bgImage: document.getElementById('bg-image'),
    bgVideo: document.getElementById('bg-video'),
    bgOverlay: document.getElementById('bg-overlay'),
    canvas: document.getElementById('particle-canvas'),
    clockTime: document.getElementById('clock-time'),
    dateWeekday: document.getElementById('date-weekday'),
    dateFull: document.getElementById('date-full'),
    userName: document.getElementById('user-name'),
    userAvatar: document.getElementById('user-avatar'),
    unlockHint: document.getElementById('unlock-hint'),
    statusPill: document.getElementById('status-pill'),
    netLabel: document.getElementById('net-label'),
    batteryStatus: document.getElementById('battery-status'),
    batteryLabel: document.getElementById('battery-label'),
    mediaPill: document.getElementById('media-pill'),
    mediaText: document.getElementById('media-text'),
    themeDrawer: document.getElementById('theme-drawer'),
    themeList: document.getElementById('theme-list'),
    btnVisualMode: document.getElementById('btn-visual-mode'),
    btnExitVisual: document.getElementById('btn-exit-visual'),
    btnThemeDrawer: document.getElementById('btn-theme-drawer'),
    btnDismiss: document.getElementById('btn-dismiss'),
    btnToggle24h: document.getElementById('btn-toggle-24h'),
    btnToggleParticles: document.getElementById('btn-toggle-particles'),
    btnOpenConfig: document.getElementById('btn-open-config'),
    toast: document.getElementById('toast')
  };

  function t(key) {
    const lang = I18N[state.config.language] || I18N.es;
    return lang[key] || I18N.en[key] || key;
  }

  function applyTranslations() {
    document.querySelectorAll('[data-i18n]').forEach((node) => {
      node.textContent = t(node.dataset.i18n);
    });
    els.unlockHint.textContent = t('unlockHint');
    els.btnToggleParticles.textContent = t('particles');
    els.btnToggle24h.textContent = state.config.clock24h ? '24H' : '12H';
    els.btnToggle24h.classList.toggle('active', state.config.clock24h);
    els.btnToggleParticles.classList.toggle('active', state.config.enableParticles);
  }

  function sendNative(type, payload = {}) {
    if (isWebView2) {
      window.chrome.webview.postMessage(JSON.stringify({ type, ...payload }));
      return true;
    }
    return false;
  }

  function showToast(message, durationMs = 2400) {
    els.toast.textContent = message;
    els.toast.classList.remove('hidden');
    clearTimeout(state.toastTimer);
    state.toastTimer = setTimeout(() => {
      els.toast.classList.add('hidden');
    }, durationMs);
  }

  // ---- Clock ----
  function updateClock() {
    const now = new Date();
    const locale = state.config.language === 'en' ? 'en-US' : 'es-ES';

    let hours = now.getHours();
    let suffix = '';
    if (!state.config.clock24h) {
      suffix = hours >= 12 ? ' PM' : ' AM';
      hours = hours % 12 || 12;
    }

    const hh = String(hours).padStart(2, '0');
    const mm = String(now.getMinutes()).padStart(2, '0');
    const ss = String(now.getSeconds()).padStart(2, '0');
    els.clockTime.textContent = state.config.showSeconds ? `${hh}:${mm}:${ss}${suffix}` : `${hh}:${mm}${suffix}`;

    const weekday = now.toLocaleDateString(locale, { weekday: 'long' });
    const dayMonth = now.toLocaleDateString(locale, { day: 'numeric', month: 'long' });
    els.dateWeekday.textContent = weekday.toUpperCase();
    els.dateFull.textContent = dayMonth.toUpperCase();
  }

  // ---- System Status Rendering ----
  function renderSystemStatus() {
    const displayName = (state.config.username || state.system.username || 'USER').trim();
    els.userName.textContent = displayName;
    els.userAvatar.textContent = displayName.charAt(0).toUpperCase() || 'U';

    els.statusPill.classList.toggle('hidden', !state.config.showSystemStatus);

    if (state.system.networkOnline) {
      els.netLabel.textContent = state.system.networkName || t('online');
    } else {
      els.netLabel.textContent = t('offline');
    }

    if (typeof state.system.batteryPercent === 'number' && state.system.batteryPercent >= 0) {
      els.batteryStatus.classList.remove('hidden');
      const bolt = state.system.batteryCharging ? '⚡ ' : '';
      els.batteryLabel.textContent = `${bolt}${Math.round(state.system.batteryPercent)}%`;
    } else {
      els.batteryStatus.classList.add('hidden');
    }

    if (state.config.showMedia && state.system.mediaTitle) {
      els.mediaPill.classList.remove('hidden');
      els.mediaText.textContent = state.system.mediaTitle;
    } else {
      els.mediaPill.classList.add('hidden');
    }
  }

  // ---- Lightweight GPU-Friendly Particle Engine ----
  const particles = {
    ctx: els.canvas.getContext('2d'),
    items: [],
    rafId: null,
    preset: 'dust',
    color: 'rgba(255,255,255,0.4)',
    count: 32,
    width: 0,
    height: 0,

    resize() {
      const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
      this.width = window.innerWidth;
      this.height = window.innerHeight;
      els.canvas.width = Math.floor(this.width * dpr);
      els.canvas.height = Math.floor(this.height * dpr);
      this.ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    },

    configure(cfg) {
      this.preset = (cfg && cfg.preset) || 'dust';
      this.color = (cfg && cfg.color) || 'rgba(255,255,255,0.4)';
      this.count = Math.min((cfg && cfg.count) || 30, 60);
      this.resize();
      this.items = Array.from({ length: this.count }, () => this.spawn(true));
      this.restart();
    },

    spawn(randomPos) {
      if (this.preset === 'mist') {
        return {
          x: randomPos ? Math.random() * this.width : -260,
          y: this.height * (0.45 + Math.random() * 0.55),
          r: 110 + Math.random() * 170,
          vx: 0.14 + Math.random() * 0.25,
          vy: (Math.random() - 0.5) * 0.05,
          alpha: 0.06 + Math.random() * 0.14
        };
      }
      if (this.preset === 'bokeh') {
        return {
          x: Math.random() * this.width,
          y: randomPos ? Math.random() * this.height : this.height + 20,
          r: 2.5 + Math.random() * 7,
          vx: (Math.random() - 0.5) * 0.18,
          vy: -(0.12 + Math.random() * 0.32),
          alpha: 0.12 + Math.random() * 0.42
        };
      }
      // dust (default)
      return {
        x: Math.random() * this.width,
        y: randomPos ? Math.random() * this.height : this.height + 10,
        r: 1 + Math.random() * 2.4,
        vx: 0.08 + Math.random() * 0.22,
        vy: -(0.08 + Math.random() * 0.26),
        alpha: 0.2 + Math.random() * 0.65
      };
    },

    stop() {
      if (this.rafId) {
        cancelAnimationFrame(this.rafId);
        this.rafId = null;
      }
      this.ctx.clearRect(0, 0, this.width, this.height);
    },

    restart() {
      this.stop();
      if (!state.config.enableParticles || document.hidden) return;
      const tick = () => {
        if (!state.config.enableParticles || document.hidden) {
          this.rafId = null;
          return;
        }
        const ctx = this.ctx;
        ctx.clearRect(0, 0, this.width, this.height);
        ctx.fillStyle = this.color;

        for (let i = 0; i < this.items.length; i++) {
          const p = this.items[i];
          p.x += p.vx;
          p.y += p.vy;

          if (p.x > this.width + p.r * 2 || p.y < -p.r * 2 || p.x < -p.r * 2) {
            this.items[i] = this.spawn(false);
            continue;
          }

          ctx.globalAlpha = p.alpha;
          if (this.preset === 'mist' || this.preset === 'bokeh') {
            const grad = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, p.r);
            grad.addColorStop(0, this.color);
            grad.addColorStop(this.preset === 'bokeh' ? 0.55 : 0.35, this.color);
            grad.addColorStop(1, 'rgba(0, 0, 0, 0)');
            ctx.fillStyle = grad;
          } else {
            ctx.fillStyle = this.color;
          }
          ctx.beginPath();
          ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
          ctx.fill();
        }
        ctx.globalAlpha = 1;
        this.rafId = requestAnimationFrame(tick);
      };
      this.rafId = requestAnimationFrame(tick);
    }
  };

  // ---- Theme Loading & Application ----
  function applyTheme(theme, persist = false) {
    if (!theme) return;
    state.currentTheme = theme;
    state.config.activeTheme = theme.id;

    const root = document.documentElement;
    const pal = theme.palette || {};
    const typ = theme.typography || {};
    const bg = theme.background || {};

    els.body.dataset.layout = theme.layout || 'split-left';
    if (pal.accent) root.style.setProperty('--accent', pal.accent);
    if (pal.accentGlow) root.style.setProperty('--accent-glow', pal.accentGlow);
    if (pal.textPrimary) root.style.setProperty('--text-primary', pal.textPrimary);
    if (pal.textMuted) root.style.setProperty('--text-muted', pal.textMuted);
    if (pal.surface) root.style.setProperty('--surface', pal.surface);
    if (pal.border) root.style.setProperty('--border', pal.border);

    if (typ.clockFont) root.style.setProperty('--clock-font', typ.clockFont);
    if (typ.clockWeight) root.style.setProperty('--clock-weight', String(typ.clockWeight));
    if (typ.clockSize) root.style.setProperty('--clock-size', typ.clockSize);
    if (typ.clockTracking) root.style.setProperty('--clock-tracking', typ.clockTracking);
    if (typ.uiFont) root.style.setProperty('--ui-font', typ.uiFont);

    els.bgOverlay.style.background = bg.overlay || 'rgba(0,0,0,0.35)';

    const assetUrl = `../themes/${encodeURIComponent(theme.id)}/${bg.file || 'bg.jpg'}`;
    if (bg.type === 'video') {
      els.bgImage.classList.remove('active');
      els.bgVideo.style.objectPosition = bg.objectPosition || 'center center';
      if (els.bgVideo.getAttribute('src') !== assetUrl) {
        els.bgVideo.src = assetUrl;
      }
      els.bgVideo.classList.add('active');
      els.bgVideo.play().catch(() => {});
    } else {
      els.bgVideo.pause();
      els.bgVideo.classList.remove('active');
      els.bgImage.style.objectPosition = bg.objectPosition || 'center center';
      els.bgImage.src = assetUrl;
      els.bgImage.classList.add('active');
    }

    particles.configure(theme.particles);
    renderThemeDrawer();

    if (persist) {
      saveConfig();
    }
  }

  function renderThemeDrawer() {
    els.themeList.innerHTML = '';
    state.themes.forEach((theme, idx) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'theme-option' + (state.currentTheme && state.currentTheme.id === theme.id ? ' active' : '');
      const thumbSrc = `../themes/${encodeURIComponent(theme.id)}/${(theme.background && theme.background.file) || 'bg.jpg'}`;
      btn.innerHTML = `
        <img class="theme-thumb" src="${thumbSrc}" alt="" loading="lazy">
        <div class="theme-info">
          <div class="theme-name">${idx + 1}. ${theme.name || theme.id}</div>
          <div class="theme-layout">${theme.layout || 'split-left'}</div>
        </div>
      `;
      btn.addEventListener('click', () => {
        applyTheme(theme, true);
        els.themeDrawer.classList.add('hidden');
      });
      els.themeList.appendChild(btn);
    });
  }

  function setVisualOnly(enabled, persist = true) {
    state.config.visualOnly = Boolean(enabled);
    els.body.dataset.visualOnly = String(state.config.visualOnly);
    if (state.config.visualOnly) {
      els.themeDrawer.classList.add('hidden');
      showToast(t('visualOn'), 2200);
    } else if (persist) {
      showToast(t('visualOff'), 1500);
    }
    if (persist) saveConfig();
  }

  function saveConfig() {
    try {
      localStorage.setItem('winlock.config', JSON.stringify(state.config));
    } catch (_) {}
    sendNative('saveConfig', { config: state.config });
  }

  // ---- Power Actions with 2-step confirmation for Restart / Shutdown ----
  function handlePowerAction(action, buttonEl) {
    const needsConfirm = action === 'restart' || action === 'shutdown';
    if (needsConfirm && state.confirmAction !== action) {
      clearConfirm();
      state.confirmAction = action;
      buttonEl.classList.add('confirming');
      showToast(action === 'restart' ? t('confirmRestart') : t('confirmShutdown'), 3200);
      state.confirmTimer = setTimeout(clearConfirm, 3200);
      return;
    }

    clearConfirm();
    if (!sendNative('power', { action })) {
      showToast(`${t('browserPreview')}: ${action.toUpperCase()}`);
    }
  }

  function clearConfirm() {
    state.confirmAction = null;
    clearTimeout(state.confirmTimer);
    document.querySelectorAll('.power-btn.confirming').forEach((b) => b.classList.remove('confirming'));
  }

  // ---- Parallax ----
  function initParallax() {
    let targetX = 0, targetY = 0;
    window.addEventListener('pointermove', (e) => {
      if (state.config.visualOnly) {
        els.body.classList.add('cursor-active');
        clearTimeout(state.cursorTimer);
        state.cursorTimer = setTimeout(() => els.body.classList.remove('cursor-active'), 1800);
      }
      if (!state.config.enableParallax) return;
      targetX = (e.clientX / window.innerWidth - 0.5) * -14;
      targetY = (e.clientY / window.innerHeight - 0.5) * -10;
      const activeMedia = els.bgVideo.classList.contains('active') ? els.bgVideo : els.bgImage;
      activeMedia.style.transform = `translate3d(${targetX.toFixed(1)}px, ${targetY.toFixed(1)}px, 0) scale(1.04)`;
    }, { passive: true });
  }

  // ---- Event Bindings ----
  function bindEvents() {
    els.btnVisualMode.addEventListener('click', () => setVisualOnly(!state.config.visualOnly, true));
    els.btnExitVisual.addEventListener('click', () => setVisualOnly(false, true));

    els.btnThemeDrawer.addEventListener('click', (e) => {
      e.stopPropagation();
      els.themeDrawer.classList.toggle('hidden');
    });

    els.btnDismiss.addEventListener('click', () => {
      if (!sendNative('dismiss')) {
        showToast(t('browserPreview'));
      }
    });

    document.querySelectorAll('.power-btn').forEach((btn) => {
      btn.addEventListener('click', () => handlePowerAction(btn.dataset.action, btn));
    });

    els.btnToggle24h.addEventListener('click', () => {
      state.config.clock24h = !state.config.clock24h;
      applyTranslations();
      updateClock();
      saveConfig();
    });

    els.btnToggleParticles.addEventListener('click', () => {
      state.config.enableParticles = !state.config.enableParticles;
      applyTranslations();
      particles.restart();
      saveConfig();
    });

    els.btnOpenConfig.addEventListener('click', () => {
      if (!sendNative('openConfig')) {
        showToast('Edita config.json en la carpeta del proyecto');
      }
    });

    document.addEventListener('click', (e) => {
      if (!els.themeDrawer.contains(e.target) && e.target !== els.btnThemeDrawer) {
        els.themeDrawer.classList.add('hidden');
      }
    });

    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') {
        if (!els.themeDrawer.classList.contains('hidden')) {
          els.themeDrawer.classList.add('hidden');
          return;
        }
        sendNative('dismiss');
      } else if (e.key === 'Enter') {
        sendNative('dismiss');
      } else if (e.key.toLowerCase() === 'v') {
        setVisualOnly(!state.config.visualOnly, true);
      } else if (e.key.toLowerCase() === 't') {
        if (!state.config.visualOnly) {
          els.themeDrawer.classList.toggle('hidden');
        }
      } else if (e.key.toLowerCase() === 'h') {
        state.config.clock24h = !state.config.clock24h;
        applyTranslations();
        updateClock();
        saveConfig();
      } else if (/^[1-9]$/.test(e.key)) {
        const idx = parseInt(e.key, 10) - 1;
        if (state.themes[idx]) {
          applyTheme(state.themes[idx], true);
        }
      }
    });

    window.addEventListener('resize', () => particles.resize(), { passive: true });
    document.addEventListener('visibilitychange', () => particles.restart());
    window.addEventListener('online', () => { state.system.networkOnline = true; renderSystemStatus(); });
    window.addEventListener('offline', () => { state.system.networkOnline = false; renderSystemStatus(); });

    // Receive messages from native Windows WebView2 host
    if (isWebView2) {
      window.chrome.webview.addEventListener('message', (event) => {
        try {
          const msg = typeof event.data === 'string' ? JSON.parse(event.data) : event.data;
          if (!msg || !msg.type) return;
          if (msg.type === 'init') {
            if (msg.config) Object.assign(state.config, msg.config);
            if (Array.isArray(msg.themes) && msg.themes.length) state.themes = msg.themes;
            if (msg.system) Object.assign(state.system, msg.system);
            applyTranslations();
            els.body.dataset.visualOnly = String(Boolean(state.config.visualOnly));
            const selected = state.themes.find((th) => th.id === state.config.activeTheme) || state.themes[0];
            applyTheme(selected, false);
            renderSystemStatus();
            updateClock();
          } else if (msg.type === 'systemStatus' && msg.system) {
            Object.assign(state.system, msg.system);
            renderSystemStatus();
          } else if (msg.type === 'setTheme' && msg.themeId) {
            const target = state.themes.find((th) => th.id === msg.themeId);
            if (target) applyTheme(target, false);
          } else if (msg.type === 'setVisualOnly') {
            setVisualOnly(Boolean(msg.value), false);
          }
        } catch (err) {
          console.error('WinLock message error:', err);
        }
      });
    }
  }

  // ---- Standalone / Browser / Lively Wallpaper Bootstrap ----
  async function bootstrapStandalone() {
    try {
      const cfgRes = await fetch('../config.json');
      if (cfgRes.ok) {
        Object.assign(state.config, await cfgRes.json());
      }
    } catch (_) {}

    try {
      const saved = localStorage.getItem('winlock.config');
      if (saved) Object.assign(state.config, JSON.parse(saved));
    } catch (_) {}

    try {
      const idxRes = await fetch('../themes/index.json');
      if (idxRes.ok) {
        const idx = await idxRes.json();
        const loaded = await Promise.all(
          (idx.themes || []).map(async (id) => {
            const r = await fetch(`../themes/${encodeURIComponent(id)}/theme.json`);
            return r.ok ? r.json() : null;
          })
        );
        state.themes = loaded.filter(Boolean);
      }
    } catch (_) {}

    // Browser Battery API fallback (Chromium/Lively)
    if (navigator.getBattery) {
      navigator.getBattery().then((bat) => {
        const sync = () => {
          state.system.batteryPercent = Math.round(bat.level * 100);
          state.system.batteryCharging = bat.charging;
          renderSystemStatus();
        };
        sync();
        bat.addEventListener('levelchange', sync);
        bat.addEventListener('chargingchange', sync);
      }).catch(() => {});
    }

    applyTranslations();
    const params = new URLSearchParams(window.location.search);
    const paramTheme = params.get('theme');
    if (params.get('visual') === '1') state.config.visualOnly = true;
    els.body.dataset.visualOnly = String(Boolean(state.config.visualOnly));
    const selected = state.themes.find((th) => th.id === (paramTheme || state.config.activeTheme)) || state.themes[0];
    applyTheme(selected, false);
    renderSystemStatus();
    updateClock();
  }

  // ---- Boot ----
  bindEvents();
  initParallax();
  updateClock();
  setInterval(updateClock, 1000);

  if (isWebView2) {
    sendNative('ready');
  } else {
    bootstrapStandalone();
  }
})();
