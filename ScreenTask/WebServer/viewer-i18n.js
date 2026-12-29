((globalScope) => {
  const LOCALES = {
    en: {
      name: 'English',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – Live Screen Viewer',
        brandTitle: 'ScreenTask Website',
        frozen: 'Frozen',
        ended: 'Sharing ended',
        retry: 'Reconnect',
        removed: 'Disconnected by the host',
        autoConnect: 'Reconnect automatically every 5 seconds',
        moreOptions: 'More options',
        sourceLiveStream: 'Live Stream',
        langSelectLabel: 'Language',
        themeToggleTitle: 'Toggle Theme',
        githubTitle: 'View on GitHub',
        connecting: 'Connecting...',
        latencyTitle: 'Round-trip network latency',
        unmuteAudio: 'Unmute Audio',
        muteAudio: 'Mute Audio',
        audioDiagTitle: 'Audio Diagnostics and Speaker Test',
        audioDiagAria: 'Audio Diagnostics',
        hideControls: 'Hide controls',
        zoomIn: 'Zoom in',
        resetZoom: 'Reset Zoom',
        screenshotTitle: 'Save Screenshot (PNG)',
        screenshotAria: 'Take Screenshot',
        enterFullscreen: 'Enter Fullscreen',
        exitFullscreen: 'Exit Fullscreen',
        connectingTitle: 'Connecting to Stream...',
        connectingDesc: 'Connecting directly to host over local network.',
        disconnectedTitle: 'Host Disconnected',
        disconnectedDesc: 'ScreenTask server was stopped or connection was lost.',
        audioBannerText: 'Stream has audio. Tap to Listen (Unmute)',
        pinTitle: 'Private Session',
        pinDesc: 'This stream is password protected. Enter the PIN or password:',
        pinErrorInvalid: 'Incorrect PIN code. Please try again.',
        pinErrorConnection: 'Connection error. Please try again.',
        pinSubmit: 'Connect to Stream',
        pinVerifying: 'Verifying...',
        audioDiagHeading: 'Audio Diagnostics',
        closeTitle: 'Close',
        speakerTestHeading: 'Speaker and Sound Test',
        speakerTestDesc: 'Play a test chime to verify that audio is reaching your phone or device speakers.',
        playTestChime: 'Play Test Chime',
        iphoneSilentTip: "Can't hear it on iPhone? Check the physical Silent switch on the side and turn up Media volume.",
        incomingAudioHeading: 'Incoming Audio Stream',
        statusLabel: 'Status:',
        audioStatusWaiting: 'Waiting for stream...',
        audioStatusStreaming: 'Streaming Audio',
        audioStatusIdle: 'Idle / Silent',
        formatLabel: 'Format:',
        inputSignalLabel: 'Input Signal Level:',
        unmuteAudioBtn: 'Unmute Audio',
        muteAudioBtn: 'Mute Audio',
        audioFormatMono: 'Mono',
        audioFormatStereo: 'Stereo',
        audioFormatChannels: '{{count}} ch',
        audioFormatFloat: '32-bit Float',
        audioFormatPcm: '16-bit PCM',
        toastFullscreenReady: '⏳ Getting fullscreen ready. Tap fullscreen again.',
        toastZoomPercent: '🔍 Zoom {{percent}}%',
        toastZoomReset: '🔍 Zoom Reset (100%)',
        toastHostSwitched: '🖥️ Host switched to: {{source}}',
        toastAudioAvailable: '🔊 Stream has audio. Tap banner to listen.',
        toastNoVideoFrame: '⚠️ No video frame to capture',
        toastScreenshotFailed: '⚠️ Failed to export screenshot',
        toastScreenshotSaved: '📸 Screenshot saved: {{filename}}',
        toastScreenshotError: '⚠️ Screenshot error: {{error}}',
        toastAudioMuted: '🔇 Audio Muted',
        toastAudioUnmuted: '🔊 Audio Unmuted'
      }
    },
    ar: {
      name: 'العربية',
      dir: 'rtl',
      strings: {
        pageTitle: 'ScreenTask 2.3 – عارض الشاشة المباشر',
        brandTitle: 'موقع ScreenTask',
        frozen: 'مجمّد',
        ended: 'انتهت المشاركة',
        retry: 'إعادة الاتصال',
        removed: 'قطع المضيف اتصالك',
        autoConnect: 'إعادة الاتصال تلقائيًا كل 5 ثوانٍ',
        moreOptions: 'خيارات إضافية',
        sourceLiveStream: 'بث مباشر',
        langSelectLabel: 'اللغة',
        themeToggleTitle: 'تبديل المظهر',
        githubTitle: 'عرض على GitHub',
        connecting: 'جارٍ الاتصال...',
        latencyTitle: 'زمن الاستجابة على الشبكة',
        unmuteAudio: 'تشغيل الصوت',
        muteAudio: 'كتم الصوت',
        audioDiagTitle: 'فحص الصوت واختبار السماعة',
        audioDiagAria: 'فحص الصوت',
        hideControls: 'إخفاء عناصر التحكم',
        zoomIn: 'تكبير',
        resetZoom: 'إعادة التكبير',
        screenshotTitle: 'حفظ لقطة شاشة (PNG)',
        screenshotAria: 'التقاط لقطة شاشة',
        enterFullscreen: 'ملء الشاشة',
        exitFullscreen: 'إنهاء ملء الشاشة',
        connectingTitle: 'جارٍ الاتصال بالبث...',
        connectingDesc: 'يتم الاتصال مباشرة بالمضيف عبر الشبكة المحلية.',
        disconnectedTitle: 'انقطع الاتصال بالمضيف',
        disconnectedDesc: 'توقف خادم ScreenTask أو انقطع الاتصال.',
        audioBannerText: 'البث يحتوي على صوت. انقر للاستماع',
        pinTitle: 'جلسة خاصة',
        pinDesc: 'هذا البث محمي برمز مرور. أدخل رمز PIN أو كلمة المرور:',
        pinErrorInvalid: 'رمز PIN غير صحيح. يرجى المحاولة مرة أخرى.',
        pinErrorConnection: 'خطأ في الاتصال. يرجى المحاولة مرة أخرى.',
        pinSubmit: 'الاتصال بالبث',
        pinVerifying: 'جارٍ التحقق...',
        audioDiagHeading: 'فحص الصوت',
        closeTitle: 'إغلاق',
        speakerTestHeading: 'اختبار السماعة والصوت',
        speakerTestDesc: 'شغّل نغمة اختبار للتأكد من وصول الصوت إلى سماعات هاتفك أو جهازك.',
        playTestChime: 'تشغيل نغمة الاختبار',
        iphoneSilentTip: 'لا تسمع الصوت على iPhone؟ تحقق من زر الصامت الجانبي وارفع مستوى صوت الوسائط.',
        incomingAudioHeading: 'بث الصوت الوارد',
        statusLabel: 'الحالة:',
        audioStatusWaiting: 'بانتظار البث...',
        audioStatusStreaming: 'يتم بث الصوت',
        audioStatusIdle: 'خامل / صامت',
        formatLabel: 'التنسيق:',
        inputSignalLabel: 'مستوى الإشارة:',
        unmuteAudioBtn: 'تشغيل الصوت',
        muteAudioBtn: 'كتم الصوت',
        audioFormatMono: 'أحادي',
        audioFormatStereo: 'ستيريو',
        audioFormatChannels: '{{count}} قناة',
        audioFormatFloat: '32-bit Float',
        audioFormatPcm: '16-bit PCM',
        toastFullscreenReady: '⏳ جارٍ تجهيز ملء الشاشة. انقر مجدداً.',
        toastZoomPercent: '🔍 التكبير {{percent}}%',
        toastZoomReset: '🔍 إعادة التكبير (100%)',
        toastHostSwitched: '🖥️ بدّل المضيف المصدر إلى: {{source}}',
        toastAudioAvailable: '🔊 البث يحتوي على صوت. انقر على الشريط للاستماع.',
        toastNoVideoFrame: '⚠️ لا يوجد إطار فيديو للالتقاط',
        toastScreenshotFailed: '⚠️ تعذر تصدير لقطة الشاشة',
        toastScreenshotSaved: '📸 تم حفظ لقطة الشاشة: {{filename}}',
        toastScreenshotError: '⚠️ خطأ في لقطة الشاشة: {{error}}',
        toastAudioMuted: '🔇 تم كتم الصوت',
        toastAudioUnmuted: '🔊 تم تشغيل الصوت'
      }
    },
    de: {
      name: 'Deutsch',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – Live-Bildschirmbetrachter',
        brandTitle: 'ScreenTask-Website',
        frozen: 'Eingefroren',
        ended: 'Freigabe beendet',
        retry: 'Neu verbinden',
        removed: 'Vom Host getrennt',
        autoConnect: 'Alle 5 Sekunden automatisch neu verbinden',
        moreOptions: 'Weitere Optionen',
        sourceLiveStream: 'Live-Stream',
        langSelectLabel: 'Sprache',
        themeToggleTitle: 'Design wechseln',
        githubTitle: 'Auf GitHub ansehen',
        connecting: 'Verbinde...',
        latencyTitle: 'Netzwerk-Latenz (Round-Trip)',
        unmuteAudio: 'Ton einschalten',
        muteAudio: 'Ton stummschalten',
        audioDiagTitle: 'Audiodiagnose und Lautsprechertest',
        audioDiagAria: 'Audiodiagnose',
        hideControls: 'Steuerung ausblenden',
        zoomIn: 'Vergrößern',
        resetZoom: 'Zoom zurücksetzen',
        screenshotTitle: 'Screenshot speichern (PNG)',
        screenshotAria: 'Screenshot aufnehmen',
        enterFullscreen: 'Vollbild aktivieren',
        exitFullscreen: 'Vollbild beenden',
        connectingTitle: 'Verbinde mit Stream...',
        connectingDesc: 'Direkte Verbindung zum Host über das lokale Netzwerk.',
        disconnectedTitle: 'Host getrennt',
        disconnectedDesc: 'ScreenTask-Server wurde gestoppt oder die Verbindung ging verloren.',
        audioBannerText: 'Stream enthält Ton. Zum Anhören tippen',
        pinTitle: 'Private Sitzung',
        pinDesc: 'Dieser Stream ist geschützt. Geben Sie die PIN oder das Passwort ein:',
        pinErrorInvalid: 'Falsche PIN. Bitte erneut versuchen.',
        pinErrorConnection: 'Verbindungsfehler. Bitte erneut versuchen.',
        pinSubmit: 'Mit Stream verbinden',
        pinVerifying: 'Prüfe...',
        audioDiagHeading: 'Audiodiagnose',
        closeTitle: 'Schließen',
        speakerTestHeading: 'Lautsprecher- und Tontest',
        speakerTestDesc: 'Spielen Sie einen Testton ab, um zu prüfen, ob Ton auf Ihrem Gerät ankommt.',
        playTestChime: 'Testton abspielen',
        iphoneSilentTip: 'Auf dem iPhone nichts zu hören? Prüfen Sie den seitlichen Stummschalter und erhöhen Sie die Medienlautstärke.',
        incomingAudioHeading: 'Eingehender Audiostream',
        statusLabel: 'Status:',
        audioStatusWaiting: 'Warte auf Stream...',
        audioStatusStreaming: 'Audio wird übertragen',
        audioStatusIdle: 'Inaktiv / Still',
        formatLabel: 'Format:',
        inputSignalLabel: 'Eingangspegel:',
        unmuteAudioBtn: 'Ton einschalten',
        muteAudioBtn: 'Ton stummschalten',
        audioFormatMono: 'Mono',
        audioFormatStereo: 'Stereo',
        audioFormatChannels: '{{count}} Kan.',
        audioFormatFloat: '32-Bit Float',
        audioFormatPcm: '16-Bit PCM',
        toastFullscreenReady: '⏳ Vollbild wird vorbereitet. Bitte erneut tippen.',
        toastZoomPercent: '🔍 Zoom {{percent}}%',
        toastZoomReset: '🔍 Zoom zurückgesetzt (100%)',
        toastHostSwitched: '🖥️ Host gewechselt zu: {{source}}',
        toastAudioAvailable: '🔊 Stream hat Ton. Banner zum Anhören antippen.',
        toastNoVideoFrame: '⚠️ Kein Videobild zum Speichern vorhanden',
        toastScreenshotFailed: '⚠️ Screenshot konnte nicht exportiert werden',
        toastScreenshotSaved: '📸 Screenshot gespeichert: {{filename}}',
        toastScreenshotError: '⚠️ Screenshot-Fehler: {{error}}',
        toastAudioMuted: '🔇 Ton stummgeschaltet',
        toastAudioUnmuted: '🔊 Ton eingeschaltet'
      }
    },
    es: {
      name: 'Español',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – Visor de pantalla en vivo',
        brandTitle: 'Sitio web de ScreenTask',
        frozen: 'En pausa',
        ended: 'Fin de la transmisión',
        retry: 'Reconectar',
        removed: 'El anfitrión te ha desconectado',
        autoConnect: 'Volver a conectar automáticamente cada 5 segundos',
        moreOptions: 'Más opciones',
        sourceLiveStream: 'Transmisión en vivo',
        langSelectLabel: 'Idioma',
        themeToggleTitle: 'Cambiar tema',
        githubTitle: 'Ver en GitHub',
        connecting: 'Conectando...',
        latencyTitle: 'Latencia de red (ida y vuelta)',
        unmuteAudio: 'Activar audio',
        muteAudio: 'Silenciar audio',
        audioDiagTitle: 'Diagnóstico de audio y prueba de altavoz',
        audioDiagAria: 'Diagnóstico de audio',
        hideControls: 'Ocultar controles',
        zoomIn: 'Acercar',
        resetZoom: 'Restablecer zoom',
        screenshotTitle: 'Guardar captura (PNG)',
        screenshotAria: 'Tomar captura de pantalla',
        enterFullscreen: 'Pantalla completa',
        exitFullscreen: 'Salir de pantalla completa',
        connectingTitle: 'Conectando a la transmisión...',
        connectingDesc: 'Conectando directamente al anfitrión por red local.',
        disconnectedTitle: 'Anfitrión desconectado',
        disconnectedDesc: 'El servidor ScreenTask se detuvo o se perdió la conexión.',
        audioBannerText: 'La transmisión tiene audio. Toca para escuchar',
        pinTitle: 'Sesión privada',
        pinDesc: 'Esta transmisión está protegida. Introduce el PIN o contraseña:',
        pinErrorInvalid: 'Código PIN incorrecto. Inténtalo de nuevo.',
        pinErrorConnection: 'Error de conexión. Inténtalo de nuevo.',
        pinSubmit: 'Conectar a la transmisión',
        pinVerifying: 'Verificando...',
        audioDiagHeading: 'Diagnóstico de audio',
        closeTitle: 'Cerrar',
        speakerTestHeading: 'Prueba de altavoz y sonido',
        speakerTestDesc: 'Reproduce un tono de prueba para verificar que el audio llega a tu dispositivo.',
        playTestChime: 'Reproducir tono de prueba',
        iphoneSilentTip: '¿No lo oyes en iPhone? Revisa el interruptor físico de silencio lateral y sube el volumen multimedia.',
        incomingAudioHeading: 'Flujo de audio entrante',
        statusLabel: 'Estado:',
        audioStatusWaiting: 'Esperando transmisión...',
        audioStatusStreaming: 'Transmitiendo audio',
        audioStatusIdle: 'Inactivo / Silencio',
        formatLabel: 'Formato:',
        inputSignalLabel: 'Nivel de señal:',
        unmuteAudioBtn: 'Activar audio',
        muteAudioBtn: 'Silenciar audio',
        audioFormatMono: 'Mono',
        audioFormatStereo: 'Estéreo',
        audioFormatChannels: '{{count}} can.',
        audioFormatFloat: '32 bits Float',
        audioFormatPcm: '16 bits PCM',
        toastFullscreenReady: '⏳ Preparando pantalla completa. Toca de nuevo.',
        toastZoomPercent: '🔍 Zoom {{percent}}%',
        toastZoomReset: '🔍 Zoom restablecido (100%)',
        toastHostSwitched: '🖥️ El anfitrión cambió a: {{source}}',
        toastAudioAvailable: '🔊 La transmisión tiene audio. Toca el aviso para escuchar.',
        toastNoVideoFrame: '⚠️ No hay imagen de video para capturar',
        toastScreenshotFailed: '⚠️ Error al exportar la captura',
        toastScreenshotSaved: '📸 Captura guardada: {{filename}}',
        toastScreenshotError: '⚠️ Error de captura: {{error}}',
        toastAudioMuted: '🔇 Audio silenciado',
        toastAudioUnmuted: '🔊 Audio activado'
      }
    },
    fr: {
      name: 'Français',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – Visionneuse en direct',
        brandTitle: 'Site Web de ScreenTask',
        frozen: 'En pause',
        ended: 'Partage terminé',
        retry: 'Se reconnecter',
        removed: 'L’hôte vous a déconnecté',
        autoConnect: 'Se reconnecter automatiquement toutes les 5 secondes',
        moreOptions: 'Plus d’options',
        sourceLiveStream: 'Flux en direct',
        langSelectLabel: 'Langue',
        themeToggleTitle: 'Changer le thème',
        githubTitle: 'Voir sur GitHub',
        connecting: 'Connexion...',
        latencyTitle: 'Latence réseau aller-retour',
        unmuteAudio: 'Activer le son',
        muteAudio: 'Couper le son',
        audioDiagTitle: 'Diagnostic audio et test haut-parleur',
        audioDiagAria: 'Diagnostic audio',
        hideControls: 'Masquer les commandes',
        zoomIn: 'Agrandir',
        resetZoom: 'Réinitialiser le zoom',
        screenshotTitle: "Enregistrer une capture d'écran (PNG)",
        screenshotAria: "Prendre une capture d'écran",
        enterFullscreen: 'Plein écran',
        exitFullscreen: 'Quitter le plein écran',
        connectingTitle: 'Connexion au flux...',
        connectingDesc: "Connexion directe à l'hôte sur le réseau local.",
        disconnectedTitle: 'Hôte déconnecté',
        disconnectedDesc: 'Le serveur ScreenTask a été arrêté ou la connexion a été perdue.',
        audioBannerText: 'Ce flux contient du son. Touchez pour écouter',
        pinTitle: 'Session privée',
        pinDesc: 'Ce flux est protégé par mot de passe. Saisissez le code PIN :',
        pinErrorInvalid: 'Code PIN incorrect. Veuillez réessayer.',
        pinErrorConnection: 'Erreur de connexion. Veuillez réessayer.',
        pinSubmit: 'Se connecter au flux',
        pinVerifying: 'Vérification...',
        audioDiagHeading: 'Diagnostic audio',
        closeTitle: 'Fermer',
        speakerTestHeading: 'Test des haut-parleurs',
        speakerTestDesc: 'Jouez un son de test pour vérifier que le son atteint bien votre appareil.',
        playTestChime: 'Jouer un son de test',
        iphoneSilentTip: "Pas de son sur iPhone ? Vérifiez le bouton Silencieux sur le côté et augmentez le volume multimédia.",
        incomingAudioHeading: 'Flux audio entrant',
        statusLabel: 'État :',
        audioStatusWaiting: 'En attente du flux...',
        audioStatusStreaming: 'Audio en cours',
        audioStatusIdle: 'Inactif / Silencieux',
        formatLabel: 'Format :',
        inputSignalLabel: "Niveau du signal d'entrée :",
        unmuteAudioBtn: 'Activer le son',
        muteAudioBtn: 'Couper le son',
        audioFormatMono: 'Mono',
        audioFormatStereo: 'Stéréo',
        audioFormatChannels: '{{count}} can.',
        audioFormatFloat: '32 bits Float',
        audioFormatPcm: '16 bits PCM',
        toastFullscreenReady: '⏳ Préparation du plein écran. Touchez à nouveau.',
        toastZoomPercent: '🔍 Zoom {{percent}} %',
        toastZoomReset: '🔍 Zoom réinitialisé (100 %)',
        toastHostSwitched: "🖥️ L'hôte est passé sur : {{source}}",
        toastAudioAvailable: '🔊 Le flux contient du son. Touchez la bannière pour écouter.',
        toastNoVideoFrame: '⚠️ Aucune image vidéo à capturer',
        toastScreenshotFailed: "⚠️ Échec de l'export de la capture",
        toastScreenshotSaved: '📸 Capture enregistrée : {{filename}}',
        toastScreenshotError: '⚠️ Erreur de capture : {{error}}',
        toastAudioMuted: '🔇 Son coupé',
        toastAudioUnmuted: '🔊 Son activé'
      }
    },
    'zh-Hans': {
      name: '简体中文',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – 实时屏幕观看器',
        brandTitle: 'ScreenTask 官网',
        frozen: '已冻结',
        ended: '共享已结束',
        retry: '重新连接',
        removed: '主机已断开你的连接',
        autoConnect: '每 5 秒自动重新连接',
        moreOptions: '更多选项',
        sourceLiveStream: '实时广播',
        langSelectLabel: '语言',
        themeToggleTitle: '切换主题',
        githubTitle: '在 GitHub 查看',
        connecting: '连接中...',
        latencyTitle: '网络往返延迟',
        unmuteAudio: '取消静音',
        muteAudio: '静音',
        audioDiagTitle: '音频诊断与扬声器测试',
        audioDiagAria: '音频诊断',
        hideControls: '隐藏控件',
        zoomIn: '放大',
        resetZoom: '重置缩放',
        screenshotTitle: '保存截图 (PNG)',
        screenshotAria: '截取屏幕',
        enterFullscreen: '进入全屏',
        exitFullscreen: '退出全屏',
        connectingTitle: '正在连接到广播...',
        connectingDesc: '正在通过局域网直连主机。',
        disconnectedTitle: '主机已断开连接',
        disconnectedDesc: 'ScreenTask 服务器已停止或连接中断。',
        audioBannerText: '当前广播包含音频，点击收听',
        pinTitle: '私密会话',
        pinDesc: '此广播受密码保护，请输入 PIN 码或密码：',
        pinErrorInvalid: 'PIN 码不正确，请重试。',
        pinErrorConnection: '连接出错，请重试。',
        pinSubmit: '连接到广播',
        pinVerifying: '验证中...',
        audioDiagHeading: '音频诊断',
        closeTitle: '关闭',
        speakerTestHeading: '扬声器与声音测试',
        speakerTestDesc: '播放测试提示音，确认手机或设备扬声器可以正常发声。',
        playTestChime: '播放测试提示音',
        iphoneSilentTip: '在 iPhone 上听不到声音？请检查机身侧面的静音开关并调高媒体音量。',
        incomingAudioHeading: '接收到的音频流',
        statusLabel: '状态：',
        audioStatusWaiting: '等待音频流...',
        audioStatusStreaming: '正在传输音频',
        audioStatusIdle: '空闲 / 无声',
        formatLabel: '格式：',
        inputSignalLabel: '输入信号电平：',
        unmuteAudioBtn: '取消静音',
        muteAudioBtn: '静音',
        audioFormatMono: '单声道',
        audioFormatStereo: '立体声',
        audioFormatChannels: '{{count}} 声道',
        audioFormatFloat: '32位浮点',
        audioFormatPcm: '16位 PCM',
        toastFullscreenReady: '⏳ 正在准备全屏，请再次点击全屏按钮。',
        toastZoomPercent: '🔍 缩放 {{percent}}%',
        toastZoomReset: '🔍 已重置缩放 (100%)',
        toastHostSwitched: '🖥️ 主机已切换画面：{{source}}',
        toastAudioAvailable: '🔊 当前广播包含音频，点击上方横幅即可收听。',
        toastNoVideoFrame: '⚠️ 暂无可截取的视频画面',
        toastScreenshotFailed: '⚠️ 导出截图失败',
        toastScreenshotSaved: '📸 截图已保存：{{filename}}',
        toastScreenshotError: '⚠️ 截图出错：{{error}}',
        toastAudioMuted: '🔇 音频已静音',
        toastAudioUnmuted: '🔊 音频已开启'
      }
    },
    'zh-Hant': {
      name: '繁體中文',
      dir: 'ltr',
      strings: {
        pageTitle: 'ScreenTask 2.3 – 即時螢幕檢視器',
        brandTitle: 'ScreenTask 官方網站',
        frozen: '已凍結',
        ended: '分享已結束',
        retry: '重新連線',
        removed: '主機已中斷你的連線',
        autoConnect: '每 5 秒自動重新連線',
        moreOptions: '更多選項',
        sourceLiveStream: '即時廣播',
        langSelectLabel: '語言',
        themeToggleTitle: '切換主題',
        githubTitle: '在 GitHub 檢視',
        connecting: '連線中...',
        latencyTitle: '網路往返延遲',
        unmuteAudio: '取消靜音',
        muteAudio: '靜音',
        audioDiagTitle: '音訊診斷與揚聲器測試',
        audioDiagAria: '音訊診斷',
        hideControls: '隱藏控制項目',
        zoomIn: '放大',
        resetZoom: '重設縮放',
        screenshotTitle: '儲存截圖 (PNG)',
        screenshotAria: '擷取螢幕畫面',
        enterFullscreen: '進入全螢幕',
        exitFullscreen: '結束全螢幕',
        connectingTitle: '正在連線至廣播...',
        connectingDesc: '正在透過區域網路直連主機。',
        disconnectedTitle: '主機已中斷連線',
        disconnectedDesc: 'ScreenTask 伺服器已停止或連線中斷。',
        audioBannerText: '目前廣播包含音訊，點選即可收聽',
        pinTitle: '私密工作階段',
        pinDesc: '此廣播受密碼保護，請輸入 PIN 碼或密碼：',
        pinErrorInvalid: 'PIN 碼不正確，請重試。',
        pinErrorConnection: '連線發生錯誤，請重試。',
        pinSubmit: '連線至廣播',
        pinVerifying: '驗證中...',
        audioDiagHeading: '音訊診斷',
        closeTitle: '關閉',
        speakerTestHeading: '揚聲器與聲音測試',
        speakerTestDesc: '播放測試提示音，確認手機或裝置揚聲器能正常發聲。',
        playTestChime: '播放測試提示音',
        iphoneSilentTip: '在 iPhone 上聽不到聲音？請檢查機身側邊的靜音開關並調高媒體音量。',
        incomingAudioHeading: '接收到的音訊串流',
        statusLabel: '狀態：',
        audioStatusWaiting: '等待串流中...',
        audioStatusStreaming: '正在傳輸音訊',
        audioStatusIdle: '閒置 / 無聲',
        formatLabel: '格式：',
        inputSignalLabel: '輸入訊號電平：',
        unmuteAudioBtn: '取消靜音',
        muteAudioBtn: '靜音',
        audioFormatMono: '單聲道',
        audioFormatStereo: '立體聲',
        audioFormatChannels: '{{count}} 聲道',
        audioFormatFloat: '32位元浮點',
        audioFormatPcm: '16位元 PCM',
        toastFullscreenReady: '⏳ 正在準備全螢幕，請再點選一次全螢幕按鈕。',
        toastZoomPercent: '🔍 縮放 {{percent}}%',
        toastZoomReset: '🔍 已重設縮放 (100%)',
        toastHostSwitched: '🖥️ 主機已切換畫面：{{source}}',
        toastAudioAvailable: '🔊 目前廣播包含音訊，點選上方橫幅即可收聽。',
        toastNoVideoFrame: '⚠️ 尚無可擷取的視訊畫面',
        toastScreenshotFailed: '⚠️ 匯出截圖失敗',
        toastScreenshotSaved: '📸 截圖已儲存：{{filename}}',
        toastScreenshotError: '⚠️ 截圖發生錯誤：{{error}}',
        toastAudioMuted: '🔇 音訊已靜音',
        toastAudioUnmuted: '🔊 音訊已開啟'
      }
    }
  };

  const SUPPORTED_CODES = Object.keys(LOCALES);
  let currentLang = 'en';

  function matchSingleTag(tag) {
    if (!tag || typeof tag !== 'string') return null;
    const cleaned = tag.trim().replace(/_/g, '-');
    if (!cleaned) return null;

    const exact = SUPPORTED_CODES.find((c) => c.toLowerCase() === cleaned.toLowerCase());
    if (exact) return exact;

    const lower = cleaned.toLowerCase();
    if (lower === 'zh' || lower.startsWith('zh-')) {
      if (
        lower.includes('hant') ||
        lower.endsWith('-tw') ||
        lower.endsWith('-hk') ||
        lower.endsWith('-mo')
      ) {
        return 'zh-Hant';
      }
      return 'zh-Hans';
    }

    const base = lower.split('-')[0];
    const baseMatch = SUPPORTED_CODES.find((c) => c.toLowerCase() === base);
    return baseMatch || null;
  }

  function resolveLanguage(preferredTags) {
    const tags = Array.isArray(preferredTags) ? preferredTags : [preferredTags];
    for (const tag of tags) {
      const matched = matchSingleTag(tag);
      if (matched) return matched;
    }
    return 'en';
  }

  function resolvePreferredLanguage(savedTag, browserTags, hostTag) {
    const savedMatch = matchSingleTag(savedTag);
    if (savedMatch) return { code: savedMatch, source: 'saved' };

    const tags = Array.isArray(browserTags) ? browserTags : [browserTags];
    for (const tag of tags) {
      const browserMatch = matchSingleTag(tag);
      if (browserMatch) return { code: browserMatch, source: 'browser' };
    }

    const hostMatch = matchSingleTag(hostTag);
    if (hostMatch) return { code: hostMatch, source: 'host' };

    return { code: 'en', source: 'default' };
  }

  function setLanguage(code) {
    const resolved = matchSingleTag(code) || 'en';
    currentLang = resolved;
    return currentLang;
  }

  function getLanguage() {
    return currentLang;
  }

  function getDirection(code) {
    const lang = matchSingleTag(code || currentLang) || 'en';
    return LOCALES[lang].dir || 'ltr';
  }

  function t(key, params) {
    const localeStrings = (LOCALES[currentLang] && LOCALES[currentLang].strings) || LOCALES.en.strings;
    let template = Object.prototype.hasOwnProperty.call(localeStrings, key)
      ? localeStrings[key]
      : (Object.prototype.hasOwnProperty.call(LOCALES.en.strings, key) ? LOCALES.en.strings[key] : key);

    if (params && typeof params === 'object') {
      template = template.replace(/\{\{(\w+)\}\}/g, (full, name) => (
        Object.prototype.hasOwnProperty.call(params, name) ? String(params[name]) : full
      ));
    }
    return template;
  }

  function applyTranslations(doc) {
    const targetDoc = doc || (typeof document !== 'undefined' ? document : null);
    if (!targetDoc) return;

    const dir = getDirection(currentLang);
    if (targetDoc.documentElement) {
      targetDoc.documentElement.lang = currentLang;
      targetDoc.documentElement.dir = dir;
    }

    targetDoc.title = t('pageTitle');

    targetDoc.querySelectorAll('[data-i18n]').forEach((el) => {
      const key = el.getAttribute('data-i18n');
      if (key) el.textContent = t(key);
    });

    targetDoc.querySelectorAll('[data-i18n-title]').forEach((el) => {
      const key = el.getAttribute('data-i18n-title');
      if (key) el.setAttribute('title', t(key));
    });

    targetDoc.querySelectorAll('[data-i18n-aria]').forEach((el) => {
      const key = el.getAttribute('data-i18n-aria');
      if (key) el.setAttribute('aria-label', t(key));
    });

    targetDoc.querySelectorAll('[data-i18n-placeholder]').forEach((el) => {
      const key = el.getAttribute('data-i18n-placeholder');
      if (key) el.setAttribute('placeholder', t(key));
    });

    const selectEl = targetDoc.getElementById('langSelect');
    if (selectEl && selectEl.value !== currentLang) {
      selectEl.value = currentLang;
    }
  }

  const api = {
    LOCALES,
    SUPPORTED_CODES,
    matchSingleTag,
    resolveLanguage,
    resolvePreferredLanguage,
    setLanguage,
    getLanguage,
    getDirection,
    t,
    applyTranslations
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  }
  if (globalScope) {
    globalScope.ScreenTaskI18n = api;
  }
})(typeof window !== 'undefined' ? window : globalThis);
