(() => {
  // Elements
  const viewerWrap = document.querySelector('.viewer-wrap');
  const fsTarget = viewerWrap || document.documentElement;
  const canvas = document.getElementById('screenCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });
  const fsVideo = document.getElementById('fullscreenVideo');
  const toolbar = document.querySelector('.floating-toolbar');
  const overlay = document.getElementById('overlayMessage');
  const overlayTitle = document.getElementById('overlayTitle');
  const overlayDesc = document.getElementById('overlayDesc');
  const fpsDisplay = document.getElementById('fpsValue');
  const resolutionDisplay = document.getElementById('resValue');
  const latencyDisplay = document.getElementById('latencyValue');
  const btnScreenshot = document.getElementById('btnScreenshot');
  const btnFullscreen = document.getElementById('btnFullscreen');
  const btnAudio = document.getElementById('btnAudio');
  const btnAudioDiag = document.getElementById('btnAudioDiag');
  const audioDiagModal = document.getElementById('audioDiagModal');
  const btnCloseAudioDiag = document.getElementById('btnCloseAudioDiag');
  const btnPlayChime = document.getElementById('btnPlayChime');
  const btnToggleAudioModal = document.getElementById('btnToggleAudioModal');
  const audioStreamStatus = document.getElementById('audioStreamStatus');
  const audioFormatInfo = document.getElementById('audioFormatInfo');
  const audioLevelPct = document.getElementById('audioLevelPct');
  const audioMeterBar = document.getElementById('audioMeterBar');
  const btnResetZoom = document.getElementById('btnResetZoom');
  const zoomHud = document.getElementById('zoomHud');
  const pinModal = document.getElementById('pinModal');
  const pinInput = document.getElementById('pinInput');
  const pinError = document.getElementById('pinError');
  const btnSubmitPin = document.getElementById('btnSubmitPin');
  const audioBanner = document.getElementById('audioBanner');
  const themeToggle = document.getElementById('themeToggle');
  const langSelect = document.getElementById('langSelect');

  // i18n helper (powered by /viewer-i18n.js)
  const i18n = window.ScreenTaskI18n;
  const t = (key, params) => (i18n ? i18n.t(key, params) : key);
  let langSource = 'default';
  let overlayState = 'connecting';
  let frozen = false;
  let sessionId = '';
  let reconnectTimer;
  const retry = document.getElementById('retry');
  const viewerMenu = document.querySelector('.viewer-menu');
  document.addEventListener('pointerdown', event => {
    if (!viewerMenu.contains(event.target)) viewerMenu.open = false;
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && viewerMenu.open) {
      viewerMenu.open = false;
      viewerMenu.querySelector('summary').focus();
      event.stopImmediatePropagation();
    }
  });
  const autoConnect = document.getElementById('autoConnect');
  const RECONNECT_MS = 5000;
  let reconnectAttempt = 0;
  // Sharing ended, this viewer was removed, or the connection was lost.
  const isOffline = () => ['ended', 'removed', 'disconnected'].includes(overlayState);

  autoConnect.checked = localStorage.getItem('st-autoconnect') !== 'off';
  autoConnect.addEventListener('change', () => {
    localStorage.setItem('st-autoconnect', autoConnect.checked ? 'on' : 'off');
    scheduleReconnect();
  });
  retry.addEventListener('click', () => reconnect(true));

  function scheduleReconnect() {
    clearTimeout(reconnectTimer);
    if (autoConnect.checked && isOffline()) reconnectTimer = setTimeout(() => reconnect(), RECONNECT_MS);
  }

  // Automatic attempts stay silent until the host answers, so the message on screen does not flicker.
  async function reconnect(manual = false) {
    if (!isOffline()) return;
    clearTimeout(reconnectTimer);
    const attempt = ++reconnectAttempt;
    const previous = overlayState;
    if (manual) {
      overlayState = 'connecting';
      updateConnection();
    }
    const probe = new AbortController();
    const deadline = setTimeout(() => probe.abort(), 4000);
    let reachable = false;
    try { reachable = (await fetchStatus(probe.signal)).ok; } catch (e) {}
    clearTimeout(deadline);
    if (attempt !== reconnectAttempt) return;
    if (!reachable) {
      overlayState = previous;
      if (manual) updateConnection();
      scheduleReconnect();
      return;
    }
    if (await checkServerStatus() && attempt === reconnectAttempt) connect();
  }

  function updateConnection() {
    const state = hasReceivedVideoFrame ? (frozen ? 'frozen' : 'live') : overlayState;
    const status = document.querySelector('.header-status');
    status.dataset.state = state;
    const label = document.getElementById('sourceLabel');
    label.title = lastSourceName;
    label.textContent = state === 'live' ? (lastSourceName.replace(/:\s*\d+\s*[×x]\s*\d+/, '') || t('sourceLiveStream')) :
      t(state === 'disconnected' ? 'disconnectedTitle' : state === 'pin' ? 'pinTitle' : state);
    document.getElementById('frozenBadge').hidden = state !== 'frozen';
    document.getElementById('streamStats').hidden = !hasReceivedVideoFrame;
    retry.hidden = document.getElementById('autoConnectRow').hidden = !isOffline();
    const stopped = state === 'ended' || state === 'removed';
    overlayDesc.hidden = stopped;
    overlayTitle.textContent = t(stopped ? state :
      state === 'disconnected' ? 'disconnectedTitle' : 'connectingTitle');
    overlayDesc.textContent = t(state === 'disconnected' ? 'disconnectedDesc' : 'connectingDesc');
  }
  let audioStreamState = 'waiting'; // 'waiting' | 'streaming' | 'idle'
  let hasReceivedVideoFrame = false;
  let lastSourceName = '';
  let lastAudioEnabled = false;
  let pinErrorKey = 'pinErrorInvalid';
  let isSubmittingPin = false;

  function applyLanguageToPage(code, source) {
    if (!i18n) return;
    i18n.setLanguage(code);
    if (source) langSource = source;
    i18n.applyTranslations(document);
    refreshDynamicTranslations();
  }

  function refreshDynamicTranslations() {
    updateConnection();
    if (audioStreamStatus) {
      if (audioStreamState === 'streaming') {
        audioStreamStatus.textContent = t('audioStatusStreaming');
      } else if (audioStreamState === 'idle') {
        audioStreamStatus.textContent = t('audioStatusIdle');
      } else {
        audioStreamStatus.textContent = t('audioStatusWaiting');
      }
    }
    if (btnSubmitPin) {
      btnSubmitPin.textContent = isSubmittingPin ? t('pinVerifying') : t('pinSubmit');
    }
    if (pinError && pinError.style.display !== 'none' && pinErrorKey) {
      pinError.textContent = t(pinErrorKey);
    }
    updateAudioBtn();
    updateAudioInfoUi();
    updateFullscreenBtn(isFullscreenActive());
  }

  // State
  let wsVideo = null;
  let wsAudio = null;
  let audioCtx = null;
  let audioGain = null;
  let isAudioMuted = true;
  let audioSampleRate = 48000;
  let audioChannels = 2;
  let audioBitsPerSample = 16;
  let nextAudioPlayTime = 0;
  let lastAudioPacketTime = 0;
  let meterDecayTimeout = null;
  let frameCount = 0;
  let lastFpsTime = performance.now();
  let currentFps = 0;
  let isConnected = false;
  let pin = localStorage.getItem('st_pin') || '';

  // Zoom and Pan State
  let scale = 1;
  let panX = 0;
  let panY = 0;
  let isDragging = false;
  let startX = 0;
  let startY = 0;
  let initialPinchDistance = null;
  let initialScale = 1;
  let lastTouchTime = 0;
  let lastPointerType = 'mouse';

  // Fullscreen & Watch-Mode Idle State
  const IDLE_HIDE_MS = 3000;
  let activeFullscreenMode = 'none'; // 'none' | 'standard' | 'webkit' | 'video' | 'immersive'
  let videoCaptureStream = null;
  let videoFsFallbackTimer = null;
  let webkitFsFallbackTimer = null;
  let orientationLocked = false;
  let idleHideTimeout = null;
  let isPointerOverToolbar = false;

  // Theme Initializer
  const savedTheme = localStorage.getItem('st-theme') || (window.matchMedia('(prefers-color-scheme: light)').matches ? 'light' : 'dark');
  document.documentElement.setAttribute('data-theme', savedTheme);

  themeToggle?.addEventListener('click', () => {
    const current = document.documentElement.getAttribute('data-theme') || 'dark';
    const next = current === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    localStorage.setItem('st-theme', next);
  });

  // Audio Context Setup
  function initAudio() {
    if (!audioCtx) {
      const AudioContextClass = window.AudioContext || window.webkitAudioContext;
      if (AudioContextClass) {
        audioCtx = new AudioContextClass();
        audioGain = audioCtx.createGain();
        audioGain.gain.value = isAudioMuted ? 0 : 1;
        audioGain.connect(audioCtx.destination);
      }
    }
    if (audioCtx && audioCtx.state === 'suspended') {
      audioCtx.resume();
    }
    // iOS Safari Audio Unlock
    try {
      if (audioCtx) {
        const unlockBuf = audioCtx.createBuffer(1, 1, 22050);
        const unlockSrc = audioCtx.createBufferSource();
        unlockSrc.buffer = unlockBuf;
        unlockSrc.connect(audioCtx.destination);
        unlockSrc.start(0);
      }
    } catch (e) {}
  }

  // One-time gesture listener to unlock Web Audio on iOS/Android
  const unlockAudioGesture = () => {
    if (audioCtx && audioCtx.state === 'suspended') {
      audioCtx.resume();
    }
    document.removeEventListener('touchstart', unlockAudioGesture);
    document.removeEventListener('touchend', unlockAudioGesture);
    document.removeEventListener('click', unlockAudioGesture);
  };
  document.addEventListener('touchstart', unlockAudioGesture, { passive: true });
  document.addEventListener('touchend', unlockAudioGesture, { passive: true });
  document.addEventListener('click', unlockAudioGesture, { passive: true });

  function playTestChime() {
    initAudio();
    if (!audioCtx) return;
    if (audioCtx.state === 'suspended') {
      audioCtx.resume();
    }
    try {
      const now = audioCtx.currentTime;

      // Note 1: E5 (659.25 Hz)
      const osc1 = audioCtx.createOscillator();
      const gain1 = audioCtx.createGain();
      osc1.type = 'sine';
      osc1.frequency.setValueAtTime(659.25, now);
      gain1.gain.setValueAtTime(0.35, now);
      gain1.gain.exponentialRampToValueAtTime(0.0001, now + 0.35);
      osc1.connect(gain1);
      gain1.connect(audioCtx.destination);
      osc1.start(now);
      osc1.stop(now + 0.35);

      // Note 2: A5 (880 Hz)
      const osc2 = audioCtx.createOscillator();
      const gain2 = audioCtx.createGain();
      osc2.type = 'sine';
      osc2.frequency.setValueAtTime(880, now + 0.2);
      gain2.gain.setValueAtTime(0.35, now + 0.2);
      gain2.gain.exponentialRampToValueAtTime(0.0001, now + 0.65);
      osc2.connect(gain2);
      gain2.connect(audioCtx.destination);
      osc2.start(now + 0.2);
      osc2.stop(now + 0.65);
    } catch (e) {}
  }

  function updateAudioBtn() {
    // Play at full level. The viewer sets the volume on the device.
    if (audioGain) {
      audioGain.gain.value = isAudioMuted ? 0 : 1;
    }

    if (isAudioMuted) {
      if (btnAudio) {
        btnAudio.innerHTML = `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M11 5 6 9H2v6h4l5 4zM16 9l6 6M22 9l-6 6"/></svg>`;
        btnAudio.title = t('unmuteAudio');
        btnAudio.setAttribute('aria-label', t('unmuteAudio'));
      }
      if (btnToggleAudioModal) {
        btnToggleAudioModal.textContent = t('unmuteAudioBtn');
        btnToggleAudioModal.classList.add('btn-primary');
      }
    } else {
      if (btnAudio) {
        btnAudio.innerHTML = `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"></polygon><path d="M19.07 4.93a10 10 0 0 1 0 14.14M15.54 8.46a5 5 0 0 1 0 7.07"></path></svg>`;
        btnAudio.title = t('muteAudio');
        btnAudio.setAttribute('aria-label', t('muteAudio'));
      }
      if (btnToggleAudioModal) {
        btnToggleAudioModal.textContent = t('muteAudioBtn');
        btnToggleAudioModal.classList.remove('btn-primary');
      }
    }
  }

  function updateAudioInfoUi() {
    if (audioFormatInfo) {
      const ch = audioChannels === 1
        ? t('audioFormatMono')
        : audioChannels === 2
          ? t('audioFormatStereo')
          : t('audioFormatChannels', { count: audioChannels });
      const fmtName = audioBitsPerSample === 32 ? t('audioFormatFloat') : t('audioFormatPcm');
      audioFormatInfo.textContent = `${audioSampleRate} Hz, ${fmtName} (${ch})`;
    }
  }

  function updateAudioMeter(peak) {
    const pct = Math.min(100, Math.round(peak * 100));
    if (audioMeterBar) audioMeterBar.style.width = `${pct}%`;
    if (audioLevelPct) audioLevelPct.textContent = `${pct}%`;
    if (audioStreamStatus) {
      audioStreamState = 'streaming';
      audioStreamStatus.textContent = t('audioStatusStreaming');
      audioStreamStatus.style.color = "var(--success)";
    }

    clearTimeout(meterDecayTimeout);
    meterDecayTimeout = setTimeout(() => {
      if (audioMeterBar) audioMeterBar.style.width = '0%';
      if (audioLevelPct) audioLevelPct.textContent = '0%';
      if (audioStreamStatus && (performance.now() - lastAudioPacketTime > 1500)) {
        audioStreamState = 'idle';
        audioStreamStatus.textContent = t('audioStatusIdle');
        audioStreamStatus.style.color = "var(--text-muted)";
      }
    }, 250);
  }

  audioBanner?.addEventListener('click', () => {
    initAudio();
    isAudioMuted = false;
    updateAudioBtn();
    if (audioBanner) audioBanner.style.display = 'none';
  });

  btnAudio?.addEventListener('click', () => {
    initAudio();
    isAudioMuted = !isAudioMuted;
    updateAudioBtn();
    if (!isAudioMuted && audioBanner) audioBanner.style.display = 'none';
  });

  function setDialogVisible(dialog, visible) {
    dialog.classList.toggle('hidden', !visible);
    const blocked = !pinModal.classList.contains('hidden') || !audioDiagModal.classList.contains('hidden');
    for (const control of [toolbar, audioBanner, document.querySelector('header')]) {
      if (control) control.inert = blocked;
    }
  }

  btnAudioDiag?.addEventListener('click', () => {
    if (!pinModal.classList.contains('hidden')) return;
    viewerMenu.open = false;
    initAudio();
    setDialogVisible(audioDiagModal, true);
    btnCloseAudioDiag.focus();
    updateAudioInfoUi();
    updateAudioBtn();
    wakeControls();
  });

  function closeDiagnostics(restoreFocus = true) {
    setDialogVisible(audioDiagModal, false);
    if (restoreFocus) btnAudioDiag.focus();
    scheduleIdleHide();
  }

  btnCloseAudioDiag.addEventListener('click', () => closeDiagnostics());
  audioDiagModal.addEventListener('click', event => {
    if (event.target === audioDiagModal) closeDiagnostics();
  });

  btnPlayChime?.addEventListener('click', () => {
    playTestChime();
  });

  btnToggleAudioModal?.addEventListener('click', () => {
    initAudio();
    isAudioMuted = !isAudioMuted;
    updateAudioBtn();
    if (!isAudioMuted && audioBanner) audioBanner.style.display = 'none';
  });

  function parseAudioFormat(arrayBuffer) {
    const view = new DataView(arrayBuffer);
    audioSampleRate = view.getInt32(1, true);
    audioChannels = view.getInt16(5, true);
    audioBitsPerSample = view.getInt16(7, true);
    updateAudioInfoUi();
  }

  function connectAudioOnly() {
    if (!isConnected) return;
    const protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    const audioWsUrl = `${protocol}//${location.host}/stream/audio?session=${sessionId}${pin ? `&pin=${encodeURIComponent(pin)}` : ''}`;

    if (wsAudio) {
      try { wsAudio.close(); } catch (e) {}
      wsAudio = null;
    }

    wsAudio = new WebSocket(audioWsUrl);
    const audioSocket = wsAudio;
    wsAudio.binaryType = 'arraybuffer';

    wsAudio.onmessage = (event) => {
      if (audioSocket !== wsAudio) return;
      if (!(event.data instanceof ArrayBuffer)) return;
      const data = new Uint8Array(event.data);
      if (data.length === 0) return;

      const packetType = data[0];
      if (packetType === 0x02) {
        if (isAudioMuted && audioBanner && audioBanner.style.display !== 'flex') {
          audioBanner.style.display = 'flex';
        }
        playPcmChunk(data.subarray(1));
      } else if (packetType === 0x03 && data.length >= 9) {
        parseAudioFormat(event.data);
      }
    };

    wsAudio.onclose = (e) => {
      if (audioSocket !== wsAudio) return;
      if (e.code === 1008 || e.code === 4001) {
        showPinModal();
      } else if (isConnected) {
        setTimeout(() => {
          if (isConnected && (!wsAudio || wsAudio.readyState === WebSocket.CLOSED)) {
            connectAudioOnly();
          }
        }, 2500);
      }
    };

    wsAudio.onerror = () => {
      try { audioSocket.close(); } catch (e) {}
    };
  }

  // Telemetry and Ping/Pong RTT Tracking
  let telemetryInterval = null;
  let currentRtt = 15;
  let telemetryDebounceTimer = null;

  function getViewModeString() {
    if (
      document.fullscreenElement ||
      document.webkitFullscreenElement ||
      document.mozFullScreenElement ||
      activeFullscreenMode === 'standard' ||
      activeFullscreenMode === 'webkit'
    ) {
      return 'Fullscreen (native)';
    }
    if (activeFullscreenMode === 'video' || (fsVideo && fsVideo.webkitDisplayingFullscreen)) {
      return 'Fullscreen (video)';
    }
    if (activeFullscreenMode === 'immersive' || document.body.classList.contains('simulated-fullscreen')) {
      return 'Immersive';
    }
    if (scale > 1.05) {
      return `Touch Zoom ${scale.toFixed(1)}x`;
    }
    return 'Fit to Screen (1.0x)';
  }

  function sendPing() {
    if (wsVideo && wsVideo.readyState === WebSocket.OPEN) {
      try {
        wsVideo.send(JSON.stringify({ type: 'ping', t: performance.now() }));
      } catch (e) {}
    }
  }

  function sendTelemetry() {
    if (wsVideo && wsVideo.readyState === WebSocket.OPEN) {
      try {
        wsVideo.send(JSON.stringify({
          type: 'telemetry',
          rtt: currentRtt,
          mode: getViewModeString()
        }));
      } catch (e) {}
    }
  }

  function debouncedSendTelemetry() {
    clearTimeout(telemetryDebounceTimer);
    telemetryDebounceTimer = setTimeout(sendTelemetry, 300);
  }

  function startTelemetryHeartbeat() {
    clearInterval(telemetryInterval);
    sendPing();
    telemetryInterval = setInterval(sendPing, 2500);
  }

  function stopTelemetryHeartbeat() {
    clearInterval(telemetryInterval);
    telemetryInterval = null;
  }

  // Connect WebSockets (Video + Audio)
  function connect() {
    clearTimeout(reconnectTimer);
    hasReceivedVideoFrame = false;
    overlayState = 'connecting';
    updateConnection();
    overlay.classList.remove('hidden');
    const protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    // crypto.randomUUID is unavailable on plain HTTP addresses.
    sessionId = Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2, '0')).join('');
    const pinParam = pin ? `&pin=${encodeURIComponent(pin)}` : '';
    const videoWsUrl = `${protocol}//${location.host}/stream/ws?session=${sessionId}${pinParam}`;

    if (wsVideo) {
      try { wsVideo.close(); } catch (e) {}
      wsVideo = null;
    }
    if (wsAudio) {
      try { wsAudio.close(); } catch (e) {}
      wsAudio = null;
    }

    // 1. Video WebSocket Channel
    wsVideo = new WebSocket(videoWsUrl);
    const socket = wsVideo;
    wsVideo.binaryType = 'arraybuffer';

    wsVideo.onopen = () => {
      if (wsVideo !== socket) return;
      isConnected = true;
      setDialogVisible(pinModal, false);
      scheduleIdleHide();
      // Connect audio channel once video connection succeeds
      connectAudioOnly();
      startTelemetryHeartbeat();
      pollStatus();
    };

    wsVideo.onmessage = async (event) => {
      if (socket !== wsVideo) return;
      // Handle text messages (ping/pong and telemetry)
      if (typeof event.data === 'string') {
        try {
          const msg = JSON.parse(event.data);
          if (msg.type === 'pong' && typeof msg.t === 'number') {
            currentRtt = Math.max(1, Math.round(performance.now() - msg.t));
            if (latencyDisplay) {
              latencyDisplay.textContent = `${currentRtt} ms`;
            }
            sendTelemetry();
          }
        } catch (e) {}
        return;
      }

      if (!(event.data instanceof ArrayBuffer)) return;

      const data = new Uint8Array(event.data);
      if (data.length === 0) return;

      const packetType = data[0];

      // 0x01 = Video Frame (JPEG)
      if (packetType === 0x01) {
        const frameBytes = data.subarray(1);
        const blob = new Blob([frameBytes], { type: 'image/jpeg' });
        try {
          const bitmap = await createImageBitmap(blob);
          if (wsVideo !== socket || !isConnected) { bitmap.close(); return; }
          if (!hasReceivedVideoFrame) {
            hasReceivedVideoFrame = true;
            overlay.classList.add('hidden');
            updateConnection();
            scheduleIdleHide();
          }
          if (canvas.width !== bitmap.width || canvas.height !== bitmap.height) {
            canvas.width = bitmap.width;
            canvas.height = bitmap.height;
          }
          const resolution = `${bitmap.width}x${bitmap.height}`;
          if (resolutionDisplay.textContent !== resolution) resolutionDisplay.textContent = resolution;
          ctx.drawImage(bitmap, 0, 0);
          bitmap.close();
          if (!videoProxyPrimed) primeVideoProxy();

          frameCount++;
          const now = performance.now();
          if (now - lastFpsTime >= 1000) {
            currentFps = frameCount;
            frameCount = 0;
            lastFpsTime = now;
            fpsDisplay.textContent = `${currentFps} FPS`;
          }
        } catch (err) {
          // Ignore transient decode errors
        }
      }
      // Fallback: 0x02 = Audio PCM Chunk (for single-channel compatibility)
      else if (packetType === 0x02) {
        if (isAudioMuted && audioBanner && audioBanner.style.display !== 'flex') {
          audioBanner.style.display = 'flex';
        }
        playPcmChunk(data.subarray(1));
      }
      // Fallback: 0x03 = Audio Format
      else if (packetType === 0x03 && data.length >= 9) {
        parseAudioFormat(event.data);
      }
      // 0x04 = Broadcast Announcement Message
      else if (packetType === 0x04) {
        try {
          const textBytes = data.subarray(1);
          const decoder = new TextDecoder('utf-8');
          const announcement = decoder.decode(textBytes);
          showToast(`📢 ${announcement}`);
        } catch (err) {}
      }
    };

    wsVideo.onclose = (e) => {
      if (wsVideo !== socket) return;
      isConnected = false;
      hasReceivedVideoFrame = false;
      frozen = false;
      lastSourceName = '';
      hideAudioBanner();
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      closeDiagnostics(false);
      stopTelemetryHeartbeat();
      if (wsAudio) {
        try { wsAudio.close(); } catch (err) {}
        wsAudio = null;
      }
      if (e.code === 1008 || e.code === 4001) {
        showPinModal();
      } else {
        overlayState = e.code !== 1000 ? 'disconnected' :
          e.reason === 'Sharing ended' ? 'ended' : e.reason === 'Kicked by host' ? 'removed' : 'disconnected';
        overlay.classList.remove('hidden');
        updateConnection();
        wakeControls();
        scheduleReconnect();
      }
    };

    wsVideo.onerror = () => {
      try { socket.close(); } catch (e) {}
    };
  }

  // Audio Playback
  function playPcmChunk(pcmBytes) {
    try {
      lastAudioPacketTime = performance.now();
      const bytesPerSample = (audioBitsPerSample === 32) ? 4 : 2;
      const sampleCount = Math.floor(pcmBytes.byteLength / bytesPerSample);
      if (sampleCount <= 0) return;

      const float32Data = new Float32Array(sampleCount);
      const view = new DataView(pcmBytes.buffer, pcmBytes.byteOffset, pcmBytes.byteLength);

      let peak = 0;
      if (audioBitsPerSample === 32) {
        for (let i = 0; i < sampleCount; i++) {
          const val = view.getFloat32(i * 4, true);
          float32Data[i] = val;
          const abs = Math.abs(val);
          if (abs > peak) peak = abs;
        }
      } else {
        // 16-bit PCM integer
        for (let i = 0; i < sampleCount; i++) {
          const val = view.getInt16(i * 2, true) / 32768.0;
          float32Data[i] = val;
          const abs = Math.abs(val);
          if (abs > peak) peak = abs;
        }
      }

      // Real-time VU meter update
      updateAudioMeter(peak);

      // If muted or audio context not active, skip playback
      if (!audioCtx || audioCtx.state !== 'running' || isAudioMuted) return;

      const numChannels = (audioChannels >= 1 && audioChannels <= 2) ? audioChannels : 1;
      const numFrames = Math.floor(sampleCount / numChannels);
      if (numFrames <= 0) return;

      const buffer = audioCtx.createBuffer(numChannels, numFrames, audioSampleRate || 48000);
      if (numChannels === 2) {
        const left = buffer.getChannelData(0);
        const right = buffer.getChannelData(1);
        for (let i = 0; i < numFrames; i++) {
          left[i] = float32Data[i * 2];
          right[i] = float32Data[i * 2 + 1];
        }
      } else {
        const mono = buffer.getChannelData(0);
        for (let i = 0; i < numFrames; i++) {
          mono[i] = float32Data[i];
        }
      }

      const source = audioCtx.createBufferSource();
      source.buffer = buffer;
      source.connect(audioGain);

      const currentTime = audioCtx.currentTime;
      if (nextAudioPlayTime < currentTime) {
        nextAudioPlayTime = currentTime + 0.05;
      } else if (nextAudioPlayTime > currentTime + 0.35) {
        nextAudioPlayTime = currentTime + 0.05;
      }

      source.start(nextAudioPlayTime);
      nextAudioPlayTime += buffer.duration;
    } catch (e) {
      console.warn('Audio playback error:', e);
    }
  }

  // Fullscreen & Watch-Mode Idle Handling (Desktop, Android, iPad, iPhone, Immersive fallback)
  const ENTER_FS_ICON = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M8 3H5a2 2 0 0 0-2 2v3m18 0V5a2 2 0 0 0-2-2h-3m0 18h3a2 2 0 0 0 2-2v-3M3 16v3a2 2 0 0 0 2 2h3"></path></svg>';
  const EXIT_FS_ICON = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M8 3v3a2 2 0 0 1-2 2H3m18 0h-3a2 2 0 0 1-2-2V3m0 18v-3a2 2 0 0 1 2-2h3M3 16h3a2 2 0 0 1 2 2v3"></path></svg>';

  function isElementVisible(el) {
    if (!el || el.classList.contains('hidden')) return false;
    return window.getComputedStyle(el).display !== 'none';
  }

  function hasBlockingOverlay() {
    return isElementVisible(pinModal) || isElementVisible(audioDiagModal) || isElementVisible(overlay);
  }

  function isFullscreenActive() {
    return !!(
      document.fullscreenElement ||
      document.webkitFullscreenElement ||
      document.mozFullScreenElement ||
      (fsVideo && fsVideo.webkitDisplayingFullscreen) ||
      activeFullscreenMode !== 'none'
    );
  }

  function detectFullscreenCapability() {
    if (document.fullscreenEnabled && typeof fsTarget.requestFullscreen === 'function') {
      return 'standard';
    }
    if (document.webkitFullscreenEnabled && typeof fsTarget.webkitRequestFullscreen === 'function') {
      return 'webkit';
    }
    if (
      fsVideo &&
      typeof canvas.captureStream === 'function' &&
      typeof fsVideo.webkitEnterFullscreen === 'function'
    ) {
      return 'video';
    }
    return 'immersive';
  }

  function tryLockLandscapeOrientation() {
    if (!/Android/i.test(navigator.userAgent)) return;
    if (!canvas || canvas.width <= 0 || canvas.width <= canvas.height) return;
    if (screen.orientation && typeof screen.orientation.lock === 'function') {
      screen.orientation.lock('landscape').then(() => {
        orientationLocked = true;
      }).catch(() => {});
    }
  }

  function unlockOrientation() {
    if (!orientationLocked) return;
    orientationLocked = false;
    if (screen.orientation && typeof screen.orientation.unlock === 'function') {
      try {
        screen.orientation.unlock();
      } catch (e) {}
    }
  }

  function clearPendingWebkitFullscreenFallback() {
    clearTimeout(webkitFsFallbackTimer);
    webkitFsFallbackTimer = null;
  }

  // Clears pending video-fullscreen timers only. The primed capture stream on
  // the proxy stays attached so the next tap can enter fullscreen synchronously.
  function stopVideoFullscreenStream() {
    clearTimeout(videoFsFallbackTimer);
    videoFsFallbackTimer = null;
  }

  function updateFullscreenBtn(isFullscreen) {
    if (!btnFullscreen) return;
    if (isFullscreen) {
      btnFullscreen.innerHTML = EXIT_FS_ICON;
      btnFullscreen.title = t('exitFullscreen');
      btnFullscreen.setAttribute('aria-label', t('exitFullscreen'));
      btnFullscreen.setAttribute('aria-pressed', 'true');
    } else {
      btnFullscreen.innerHTML = ENTER_FS_ICON;
      btnFullscreen.title = t('enterFullscreen');
      btnFullscreen.setAttribute('aria-label', t('enterFullscreen'));
      btnFullscreen.setAttribute('aria-pressed', 'false');
    }
    sendTelemetry();
  }

  function wakeControls() {
    document.body.classList.remove('fs-idle');
    toolbar.classList.remove('autohide');
    scheduleIdleHide();
  }

  function hideControls() {
    toolbar.classList.add('autohide');
    document.body.classList.toggle('fs-idle', isFullscreenActive());
  }

  function scheduleIdleHide() {
    clearTimeout(idleHideTimeout);
    idleHideTimeout = setTimeout(() => {
      if (viewerMenu.open || hasBlockingOverlay() || (!isFullscreenActive() && isPointerOverToolbar) ||
          toolbar.querySelector(':focus-visible')) return;
      hideControls();
    }, IDLE_HIDE_MS);
  }

  toolbar.addEventListener('focusin', wakeControls);
  toolbar.addEventListener('focusout', scheduleIdleHide);
  document.getElementById('btnHide').addEventListener('click', () => {
    isPointerOverToolbar = false;
    canvas.focus({ preventScroll: true });
    hideControls();
  });
  document.getElementById('btnZoom').addEventListener('click', () => {
    scale = 2;
    applyTransform();
    btnResetZoom.focus({ preventScroll: true });
  });

  function syncFullscreenUi() {
    isPointerOverToolbar = false;
    const active = isFullscreenActive();
    document.documentElement.classList.toggle('fs-active', active);
    document.body.classList.toggle('fs-active', active);
    document.body.classList.remove('fs-idle');
    if (toolbar) toolbar.classList.remove('autohide');
    updateFullscreenBtn(active);
    scheduleIdleHide();
  }

  function enterImmersiveMode() {
    clearPendingWebkitFullscreenFallback();
    stopVideoFullscreenStream();
    activeFullscreenMode = 'immersive';
    document.documentElement.classList.add('simulated-fullscreen');
    document.body.classList.add('simulated-fullscreen');
    window.scrollTo(0, 1);
    syncFullscreenUi();
  }

  function exitImmersiveMode() {
    document.documentElement.classList.remove('simulated-fullscreen');
    document.body.classList.remove('simulated-fullscreen');
    if (activeFullscreenMode === 'immersive') {
      activeFullscreenMode = 'none';
    }
    syncFullscreenUi();
  }

  function enterStandardFullscreen() {
    const onResolve = () => {
      if (document.fullscreenElement || document.webkitFullscreenElement) {
        activeFullscreenMode = document.fullscreenElement ? 'standard' : 'webkit';
        tryLockLandscapeOrientation();
        syncFullscreenUi();
      } else {
        enterImmersiveMode();
      }
    };

    try {
      const promise = fsTarget.requestFullscreen({ navigationUI: 'hide' });
      if (promise && typeof promise.then === 'function') {
        promise.then(onResolve).catch(() => {
          enterImmersiveMode();
        });
      }
    } catch (e) {
      try {
        const retry = fsTarget.requestFullscreen();
        if (retry && typeof retry.then === 'function') {
          retry.then(onResolve).catch(() => {
            enterImmersiveMode();
          });
        }
      } catch (err) {
        enterImmersiveMode();
      }
    }
  }

  function enterWebkitFullscreen() {
    clearPendingWebkitFullscreenFallback();
    try {
      const res = fsTarget.webkitRequestFullscreen();
      if (res && typeof res.then === 'function') {
        res.then(() => {
          clearPendingWebkitFullscreenFallback();
          if (document.webkitFullscreenElement || document.fullscreenElement) {
            activeFullscreenMode = document.fullscreenElement ? 'standard' : 'webkit';
            tryLockLandscapeOrientation();
            syncFullscreenUi();
          } else {
            enterImmersiveMode();
          }
        }).catch(() => {
          clearPendingWebkitFullscreenFallback();
          enterImmersiveMode();
        });
      }
    } catch (e) {
      enterImmersiveMode();
      return;
    }

    webkitFsFallbackTimer = setTimeout(() => {
      webkitFsFallbackTimer = null;
      if (!document.webkitFullscreenElement && !document.fullscreenElement) {
        enterImmersiveMode();
      }
    }, 500);
  }

  // iPhone path: the hidden <video> proxy must already have metadata when the
  // user taps, because webkitEnterFullscreen() needs transient user activation.
  // We prime the proxy as soon as the first stream frame is on the canvas.
  // Muted inline video may autoplay on iOS, so priming needs no gesture.
  let videoProxyPrimed = false;

  function isVideoProxyReady() {
    return !!(videoProxyPrimed && fsVideo && videoCaptureStream && fsVideo.readyState >= 1);
  }

  function primeVideoProxy() {
    if (videoProxyPrimed) return;
    if (!fsVideo || !canvas || canvas.width === 0 || canvas.height === 0) return;
    if (detectFullscreenCapability() !== 'video') return;

    let stream;
    try {
      stream = canvas.captureStream(30);
    } catch (e) {
      return;
    }
    if (!stream || typeof stream.getVideoTracks !== 'function' || !stream.getVideoTracks().length) return;

    videoProxyPrimed = true;
    videoCaptureStream = stream;
    fsVideo.muted = true;
    fsVideo.playsInline = true;
    fsVideo.setAttribute('playsinline', '');
    fsVideo.setAttribute('muted', '');
    fsVideo.srcObject = stream;
    try {
      const p = fsVideo.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    } catch (e) {}
  }

  function enterVideoFullscreen() {
    if (!isVideoProxyReady()) {
      // Not ready yet: start priming and ask for a second tap. Calling
      // webkitEnterFullscreen() later from an event would lose the gesture.
      primeVideoProxy();
      showToast(t('toastFullscreenReady'));
      return;
    }

    try {
      const p = fsVideo.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    } catch (e) {}

    try {
      fsVideo.webkitEnterFullscreen();
    } catch (e) {
      enterImmersiveMode();
      return;
    }

    // webkitbeginfullscreen sets the mode. Guard against a silent refusal.
    clearTimeout(videoFsFallbackTimer);
    videoFsFallbackTimer = setTimeout(() => {
      videoFsFallbackTimer = null;
      if (fsVideo.webkitDisplayingFullscreen) {
        activeFullscreenMode = 'video';
        syncFullscreenUi();
      } else if (activeFullscreenMode === 'none') {
        enterImmersiveMode();
      }
    }, 800);
  }

  function exitFullscreen() {
    clearPendingWebkitFullscreenFallback();
    unlockOrientation();

    if (activeFullscreenMode === 'immersive' || document.body.classList.contains('simulated-fullscreen')) {
      exitImmersiveMode();
      return;
    }

    if (activeFullscreenMode === 'video' || (fsVideo && fsVideo.webkitDisplayingFullscreen)) {
      try {
        if (fsVideo && typeof fsVideo.webkitExitFullscreen === 'function') {
          fsVideo.webkitExitFullscreen();
        }
      } catch (e) {}
      stopVideoFullscreenStream();
      activeFullscreenMode = 'none';
      syncFullscreenUi();
      return;
    }

    if (document.fullscreenElement && typeof document.exitFullscreen === 'function') {
      document.exitFullscreen().catch(() => {
        activeFullscreenMode = 'none';
        syncFullscreenUi();
      });
      return;
    }

    if (document.webkitFullscreenElement && typeof document.webkitExitFullscreen === 'function') {
      try {
        document.webkitExitFullscreen();
      } catch (e) {
        activeFullscreenMode = 'none';
        syncFullscreenUi();
      }
      return;
    }

    activeFullscreenMode = 'none';
    syncFullscreenUi();
  }

  function toggleFullscreen() {
    if (isFullscreenActive()) {
      exitFullscreen();
      return;
    }

    const capability = detectFullscreenCapability();
    if (capability === 'standard') {
      enterStandardFullscreen();
    } else if (capability === 'webkit') {
      enterWebkitFullscreen();
    } else if (capability === 'video') {
      enterVideoFullscreen();
    } else {
      enterImmersiveMode();
    }
  }

  btnFullscreen?.addEventListener('click', toggleFullscreen);

  function handleNativeFullscreenChange() {
    clearPendingWebkitFullscreenFallback();
    const nativeEl = document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement;
    if (nativeEl) {
      activeFullscreenMode = document.fullscreenElement ? 'standard' : 'webkit';
      tryLockLandscapeOrientation();
    } else {
      unlockOrientation();
      if (activeFullscreenMode === 'standard' || activeFullscreenMode === 'webkit') {
        activeFullscreenMode = 'none';
      }
    }
    syncFullscreenUi();
  }

  document.addEventListener('fullscreenchange', handleNativeFullscreenChange);
  document.addEventListener('webkitfullscreenchange', handleNativeFullscreenChange);
  document.addEventListener('fullscreenerror', () => {
    if (activeFullscreenMode === 'none') {
      enterImmersiveMode();
    }
  });
  document.addEventListener('webkitfullscreenerror', () => {
    clearPendingWebkitFullscreenFallback();
    if (activeFullscreenMode === 'none') {
      enterImmersiveMode();
    }
  });

  fsVideo?.addEventListener('webkitbeginfullscreen', () => {
    clearTimeout(videoFsFallbackTimer);
    videoFsFallbackTimer = null;
    activeFullscreenMode = 'video';
    syncFullscreenUi();
  });

  fsVideo?.addEventListener('webkitendfullscreen', () => {
    stopVideoFullscreenStream();
    if (activeFullscreenMode === 'video') {
      activeFullscreenMode = 'none';
    }
    syncFullscreenUi();
  });

  window.addEventListener('pointermove', wakeControls, { passive: true });
  window.addEventListener('pointerdown', wakeControls, { passive: true });
  window.addEventListener('touchstart', wakeControls, { passive: true });
  window.addEventListener('keydown', wakeControls, { passive: true });
  window.addEventListener('resize', scheduleIdleHide, { passive: true });

  toolbar?.addEventListener('pointerenter', (e) => {
    if (e.pointerType === 'mouse' && !isFullscreenActive()) {
      isPointerOverToolbar = true;
      clearTimeout(idleHideTimeout);
    }
  });
  toolbar?.addEventListener('pointerleave', (e) => {
    if (e.pointerType === 'mouse') {
      isPointerOverToolbar = false;
      scheduleIdleHide();
    }
  });

  // Touch Zoom & Pan Handlers
  function applyTransform() {
    document.getElementById('btnZoom').style.display = scale > 1 ? 'none' : 'inline-flex';
    canvas.style.transform = `translate(${panX}px, ${panY}px) scale(${scale})`;
    if (scale > 1) {
      zoomHud.style.display = 'block';
      zoomHud.textContent = `${Math.round(scale * 100)}%`;
      btnResetZoom.style.display = 'inline-flex';
    } else {
      zoomHud.style.display = 'none';
      btnResetZoom.style.display = 'none';
    }
    wakeControls();
    debouncedSendTelemetry();
  }

  btnResetZoom?.addEventListener('click', () => {
    scale = 1;
    panX = 0;
    panY = 0;
    applyTransform();
    document.getElementById('btnZoom').focus({ preventScroll: true });
  });

  // Mouse wheel zoom
  canvas.addEventListener('wheel', (e) => {
    e.preventDefault();
    const zoomDelta = e.deltaY < 0 ? 1.15 : 0.85;
    scale = Math.min(Math.max(1, scale * zoomDelta), 5);
    if (scale === 1) {
      panX = 0;
      panY = 0;
    }
    applyTransform();
  }, { passive: false });

  // Mouse Drag to Pan
  canvas.addEventListener('mousedown', (e) => {
    if (scale > 1) {
      isDragging = true;
      startX = e.clientX - panX;
      startY = e.clientY - panY;
    }
  });

  window.addEventListener('mousemove', (e) => {
    if (isDragging) {
      panX = e.clientX - startX;
      panY = e.clientY - startY;
      applyTransform();
    }
  });

  window.addEventListener('mouseup', () => {
    isDragging = false;
  });

  // Mouse Double-Click on Canvas Toggles Fullscreen (Touch Keeps Double-Tap Zoom)
  canvas.addEventListener('pointerdown', (e) => {
    if (e.pointerType) {
      lastPointerType = e.pointerType;
    }
  }, { passive: true });

  canvas.addEventListener('dblclick', (e) => {
    if (lastPointerType === 'touch' || (performance.now() - lastTouchTime) < 700) {
      return;
    }
    e.preventDefault();
    toggleFullscreen();
  });

  // Touch Pinch-to-Zoom & Double-tap
  let lastTapTime = 0;

  canvas.addEventListener('touchstart', (e) => {
    lastTouchTime = performance.now();
    lastPointerType = 'touch';
    if (e.touches.length === 2) {
      initialPinchDistance = getDistance(e.touches[0], e.touches[1]);
      initialScale = scale;
    } else if (e.touches.length === 1 && scale > 1) {
      isDragging = true;
      startX = e.touches[0].clientX - panX;
      startY = e.touches[0].clientY - panY;
    }
  });

  canvas.addEventListener('touchmove', (e) => {
    if (e.touches.length === 2 && initialPinchDistance) {
      e.preventDefault();
      const currentDistance = getDistance(e.touches[0], e.touches[1]);
      scale = Math.min(Math.max(1, initialScale * (currentDistance / initialPinchDistance)), 5);
      if (scale === 1) {
        panX = 0;
        panY = 0;
      }
      applyTransform();
    } else if (e.touches.length === 1 && isDragging) {
      panX = e.touches[0].clientX - startX;
      panY = e.touches[0].clientY - startY;
      applyTransform();
    }
  }, { passive: false });

  canvas.addEventListener('touchend', (e) => {
    initialPinchDistance = null;
    isDragging = false;

    // Double-tap to zoom toggle (100% <-> 200%)
    const currentTime = performance.now();
    lastTouchTime = currentTime;
    const tapInterval = currentTime - lastTapTime;
    if (tapInterval < 300 && tapInterval > 50 && (!e.touches || e.touches.length === 0)) {
      if (scale > 1) {
        scale = 1;
        panX = 0;
        panY = 0;
      } else {
        scale = 2;
        panX = 0;
        panY = 0;
      }
      applyTransform();
      showToast(scale > 1 ? t('toastZoomPercent', { percent: 200 }) : t('toastZoomReset'));
    }
    lastTapTime = currentTime;
  });

  function getDistance(t1, t2) {
    const dx = t1.clientX - t2.clientX;
    const dy = t1.clientY - t2.clientY;
    return Math.sqrt(dx * dx + dy * dy);
  }

  async function submitPin() {
    const enteredPin = pinInput.value.trim();
    if (!enteredPin || isSubmittingPin) return;

    if (pinError) pinError.style.display = 'none';
    isSubmittingPin = true;
    btnSubmitPin.disabled = true;
    btnSubmitPin.textContent = t('pinVerifying');

    try {
      const res = await fetch('/api/auth', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ pin: enteredPin })
      });
      const data = await res.json();
      if (data.success) {
        pin = enteredPin;
        localStorage.setItem('st_pin', pin);
        setDialogVisible(pinModal, false);
        scheduleIdleHide();
        isSubmittingPin = false;
        btnSubmitPin.disabled = false;
        btnSubmitPin.textContent = t('pinSubmit');
        // Load the session details that were hidden before the PIN was accepted.
        if (await checkServerStatus()) connect();
      } else {
        if (pinError) {
          pinErrorKey = data.errorCode === 'invalid_pin' || !data.message ? 'pinErrorInvalid' : '';
          pinError.textContent = pinErrorKey ? t(pinErrorKey) : data.message;
          pinError.style.display = 'block';
        }
        pinInput.focus();
        pinInput.select();
        isSubmittingPin = false;
        btnSubmitPin.disabled = false;
        btnSubmitPin.textContent = t('pinSubmit');
      }
    } catch (e) {
      if (pinError) {
        pinErrorKey = 'pinErrorConnection';
        pinError.textContent = t('pinErrorConnection');
        pinError.style.display = 'block';
      }
      isSubmittingPin = false;
      btnSubmitPin.disabled = false;
      btnSubmitPin.textContent = t('pinSubmit');
    }
  }

  function showPinModal() {
    clearTimeout(reconnectTimer);
    isConnected = false;
    stopTelemetryHeartbeat();
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    overlayState = 'pin';
    frozen = false;
    lastSourceName = '';
    viewerMenu.open = false;
    hideAudioBanner();
    hasReceivedVideoFrame = false;
    updateConnection();
    if (wsVideo) {
      try { wsVideo.close(); } catch (e) {}
      wsVideo = null;
    }
    if (wsAudio) {
      try { wsAudio.close(); } catch (e) {}
      wsAudio = null;
    }
    overlay.classList.add('hidden');
    closeDiagnostics(false);
    setDialogVisible(pinModal, true);
    wakeControls();
    if (pinError) pinError.style.display = 'none';
    pinInput.focus();
  }

  function hideAudioBanner() {
    if (audioBanner) audioBanner.style.display = 'none';
  }

  const fetchStatus = signal => fetch('/api/status', { headers: pin ? { 'X-ScreenTask-Pin': pin } : {}, signal });

  async function checkServerStatus() {
    try {
      const res = await fetchStatus();
      if (!res.ok) return true;
      const status = await res.json();
      if (i18n && langSource === 'default' && status.language) {
        const matchedHost = i18n.matchSingleTag(status.language);
        if (matchedHost) {
          applyLanguageToPage(matchedHost, 'host');
        }
      }
      if (status.requirePin && !status.authorized) {
        localStorage.removeItem('st_pin');
        pin = '';
        showPinModal();
        return false;
      }
      frozen = !!status.frozen;
      lastSourceName = status.sourceName || '';
      lastAudioEnabled = !!status.audioEnabled;
      if (status.audioEnabled && isAudioMuted && audioBanner) audioBanner.style.display = 'flex';
      return true;
    } catch (e) {
      return true;
    }
  }

  // Toast notifications helper
  function showToast(message) {
    let container = document.getElementById('toastContainer');
    if (!container) {
      container = document.createElement('div');
      container.id = 'toastContainer';
      container.setAttribute('role', 'status');
      container.className = 'toast-container';
      (viewerWrap || document.body).appendChild(container);
    }
    const toast = document.createElement('div');
    toast.className = 'toast';
    toast.textContent = message;
    container.appendChild(toast);
    setTimeout(() => {
      toast.remove();
    }, 3000);
  }

  async function pollStatus() {
    if (!isConnected) return;
    const socket = wsVideo;
    try {
      const res = await fetchStatus();
      if (res.ok) {
        const data = await res.json();
        if (!isConnected || socket !== wsVideo || data.authorized === false) return;
        frozen = !!data.frozen;
        if (data.sourceName && data.sourceName !== lastSourceName) {
          if (lastSourceName !== '') {
            showToast(t('toastHostSwitched', { source: data.sourceName }));
          }
          lastSourceName = data.sourceName;
        }
        updateConnection();

        if (data.audioEnabled !== undefined && data.audioEnabled !== lastAudioEnabled) {
          if (data.audioEnabled && isAudioMuted) {
            if (audioBanner) audioBanner.style.display = 'flex';
            showToast(t('toastAudioAvailable'));
          }
          lastAudioEnabled = data.audioEnabled;
        }
      }
    } catch (e) {}
  }

  setInterval(pollStatus, 3000);

  // One-click Screenshot Capture
  function takeScreenshot() {
    if (!hasReceivedVideoFrame || !canvas || canvas.width === 0 || canvas.height === 0) {
      showToast(t('toastNoVideoFrame'));
      return;
    }
    try {
      const now = new Date();
      const pad = (n) => String(n).padStart(2, '0');
      const timestamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
      const filename = `screentask-${timestamp}.png`;

      canvas.toBlob((blob) => {
        if (!blob) {
          showToast(t('toastScreenshotFailed'));
          return;
        }
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        showToast(t('toastScreenshotSaved', { filename }));
      }, 'image/png');
    } catch (e) {
      showToast(t('toastScreenshotError', { error: e.message || 'unknown' }));
    }
  }

  btnScreenshot?.addEventListener('click', takeScreenshot);

  // Keyboard Shortcuts (F = Fullscreen, M = Mute, Esc = Exit Immersive / Zoom Reset, 0 = Zoom Reset, +/- = Zoom, S = Screenshot)
  window.addEventListener('keydown', (e) => {
    const enteringPin = !pinModal.classList.contains('hidden');
    if (enteringPin || !audioDiagModal.classList.contains('hidden')) {
      if (e.key === 'Escape' && !enteringPin) {
        e.preventDefault();
        closeDiagnostics();
      } else if (e.key === 'Tab') {
        const dialog = enteringPin ? pinModal : audioDiagModal;
        const first = enteringPin ? pinInput : btnCloseAudioDiag;
        const last = enteringPin ? (btnSubmitPin.disabled ? pinInput : btnSubmitPin) : btnPlayChime;
        if (!dialog.contains(document.activeElement) || document.activeElement === (e.shiftKey ? first : last)) {
          e.preventDefault();
          (e.shiftKey ? last : first).focus();
        }
      }
      return;
    }
    const activeEl = document.activeElement;
    if (activeEl && (activeEl.tagName === 'INPUT' || activeEl.tagName === 'TEXTAREA' || activeEl.tagName === 'SELECT')) {
      return;
    }

    const hasModifier = e.ctrlKey || e.metaKey || e.altKey;

    if (!hasModifier && (e.key === 'f' || e.key === 'F')) {
      e.preventDefault();
      toggleFullscreen();
    } else if (!hasModifier && (e.key === 'm' || e.key === 'M')) {
      e.preventDefault();
      initAudio();
      isAudioMuted = !isAudioMuted;
      updateAudioBtn();
      if (!isAudioMuted && audioBanner) audioBanner.style.display = 'none';
      showToast(isAudioMuted ? t('toastAudioMuted') : t('toastAudioUnmuted'));
    } else if (!hasModifier && (e.key === 's' || e.key === 'S')) {
      e.preventDefault();
      takeScreenshot();
    } else if (e.key === 'Escape') {
      if (activeFullscreenMode === 'immersive' || document.body.classList.contains('simulated-fullscreen')) {
        e.preventDefault();
        exitFullscreen();
      } else if (scale > 1) {
        e.preventDefault();
        scale = 1;
        panX = 0;
        panY = 0;
        applyTransform();
        showToast(t('toastZoomReset'));
      }
    } else if (!hasModifier && e.key === '0') {
      if (scale > 1) {
        e.preventDefault();
        scale = 1;
        panX = 0;
        panY = 0;
        applyTransform();
        showToast(t('toastZoomReset'));
      }
    } else if (e.key === '+' || e.key === '=') {
      e.preventDefault();
      scale = Math.min(5, scale + 0.25);
      applyTransform();
      showToast(t('toastZoomPercent', { percent: Math.round(scale * 100) }));
    } else if (e.key === '-' || e.key === '_') {
      e.preventDefault();
      scale = Math.max(1, scale - 0.25);
      if (scale === 1) {
        panX = 0;
        panY = 0;
      }
      applyTransform();
      showToast(t('toastZoomPercent', { percent: Math.round(scale * 100) }));
    }
  });

  // Language Initializer (runs after all constants and state bindings are initialized)
  if (i18n) {
    const savedLang = localStorage.getItem('st-lang');
    const browserLangs = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language];
    const resolved = i18n.resolvePreferredLanguage(savedLang, browserLangs, null);
    applyLanguageToPage(resolved.code, resolved.source);
  }

  langSelect?.addEventListener('change', (e) => {
    const chosen = e.target.value;
    localStorage.setItem('st-lang', chosen);
    applyLanguageToPage(chosen, 'saved');
  });

  btnSubmitPin?.addEventListener('click', submitPin);
  pinInput?.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') submitPin();
  });

  (async () => {
    const ok = await checkServerStatus();
    if (ok) connect();
  })();
})();
