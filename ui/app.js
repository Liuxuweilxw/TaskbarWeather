(function () {
    'use strict';

    var hasHost = !!(window.chrome && window.chrome.webview);
    var bgCanvas = document.getElementById('weather-bg-canvas');
    var overlayCanvas = document.getElementById('weather-overlay-canvas');
    var appShell = document.getElementById('app-shell');

    var weatherFx = new window.WeatherCanvasEngine(bgCanvas, overlayCanvas, { drawSky: true });

    var state = {
        weather: null,
        config: {
            CurrentCity: { Name: '北京', Admin: '北京市', Country: '中国', Latitude: 39.9042, Longitude: 116.4074 },
            SavedCities: [],
            UseFahrenheit: false,
            ThemeMode: 'system'
        },
        systemLightTheme: true,
        previewScene: null,
        isPinned: false,
        expandedDayIndex: -1,
        toastTimer: null,
        searchTimer: null,
        paused: false,
        rafId: null,
        lastRenderTs: 0,
        lastAppliedReveal: -1,
        scrollRafId: null,
        reveal: 1.0,
        revealFrom: 1.0,
        revealTarget: 1.0,
        revealStartTs: 0,
        revealDurationMs: 140,
        hiding: false
    };

    var SCENE_PRESETS = [
        { key: null, label: '实时' },
        { key: 'clear-day', label: '晴天', hour: 13 },
        { key: 'clear-night', label: '晴夜', hour: 22 },
        { key: 'partly-cloudy-day', label: '多云', hour: 14 },
        { key: 'cloudy', label: '阴天', hour: 12 },
        { key: 'rain-light', label: '小雨', hour: 15 },
        { key: 'rain-heavy', label: '暴雨', hour: 16 },
        { key: 'thunderstorm', label: '雷暴', hour: 20 },
        { key: 'snow', label: '大雪', hour: 11 },
        { key: 'fog', label: '浓雾', hour: 7 }
    ];

    var topbar = document.getElementById('topbar');
    var topbarCityName = document.getElementById('topbar-city-name');
    var cityTrigger = document.getElementById('city-trigger');
    var previewToggleBtn = document.getElementById('preview-toggle-btn');
    var unitToggleBtn = document.getElementById('unit-toggle-btn');
    var refreshBtn = document.getElementById('refresh-btn');
    var pinBtn = document.getElementById('pin-btn');
    var previewDrawer = document.getElementById('preview-drawer');
    var previewStrip = document.getElementById('preview-strip');
    var cityDrawer = document.getElementById('city-drawer');
    var citySearchInput = document.getElementById('city-search-input');
    var autoLocateBtn = document.getElementById('auto-locate-btn');
    var searchResultsSection = document.getElementById('search-results-section');
    var searchResultsList = document.getElementById('search-results-list');
    var savedCitiesList = document.getElementById('saved-cities-list');
    var scrollContainer = document.getElementById('scroll-container');
    var scrollVeil = document.getElementById('win11-scroll-veil');
    var hourlyCard = document.getElementById('hourly-card');
    var statusToast = document.getElementById('status-toast');

    function postToHost(msg) {
        if (hasHost) {
            window.chrome.webview.postMessage(msg);
        }
    }

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function toDisplayTemp(c) {
        if (state.config && state.config.UseFahrenheit) {
            return c * 9 / 5 + 32;
        }
        return c;
    }

    function fmtTemp(c) {
        return Math.round(toDisplayTemp(c)) + '°';
    }

    function showToast(text, isError) {
        if (!text) return;
        statusToast.textContent = text;
        statusToast.className = 'status-toast show' + (isError ? ' error' : '');
        if (state.toastTimer) clearTimeout(state.toastTimer);
        state.toastTimer = setTimeout(function () {
            statusToast.className = 'status-toast';
        }, 2400);
    }

    function getWindDirectionText(deg) {
        var dirs = ['北风', '东北风', '东风', '东南风', '南风', '西南风', '西风', '西北风'];
        var idx = Math.round(((deg % 360) + 360) % 360 / 45) % 8;
        return dirs[idx];
    }

    function getBeaufortScale(kmh) {
        var ms = kmh / 3.6;
        var thresholds = [0.2, 1.5, 3.3, 5.4, 7.9, 10.7, 13.8, 17.1, 20.7, 24.4, 28.4, 32.6];
        for (var i = 0; i < thresholds.length; i++) {
            if (ms <= thresholds[i]) return i + '级';
        }
        return '12级+';
    }

    function getUvInfo(uv) {
        if (uv < 3) return { label: '弱', tip: '无需特别防晒，可放心户外活动。' };
        if (uv < 6) return { label: '中等', tip: '建议涂抹防晒霜并佩戴太阳镜。' };
        if (uv < 8) return { label: '强', tip: '正午时段注意遮阳，加强防晒。' };
        if (uv < 11) return { label: '很强', tip: '尽量减少暴晒，外出需全面防护。' };
        return { label: '极强', tip: '避免长时间户外暴露。' };
    }

    function getAqiTip(aqi) {
        if (aqi <= 50) return '空气清新，适合户外运动与通风。';
        if (aqi <= 100) return '空气质量良好，敏感人群注意适当防护。';
        if (aqi <= 150) return '轻度污染，建议减少长时间高强度户外活动。';
        if (aqi <= 200) return '中度污染，外出建议佩戴防护口罩。';
        if (aqi <= 300) return '重度污染，尽量减少外出并开启空气净化。';
        return '严重污染，建议避免户外活动并紧闭门窗。';
    }

    function parseMinutes(hhmm) {
        if (!hhmm || hhmm.indexOf(':') < 0) return -1;
        var parts = hhmm.split(':');
        return parseInt(parts[0], 10) * 60 + parseInt(parts[1], 10);
    }

    function getWeatherSvg(iconKey, size) {
        var s = size || 22;
        switch (iconKey) {
            case 'clear-day':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<circle cx="12" cy="12" r="5" fill="var(--icon-sun)"/>' +
                    '<g stroke="var(--icon-sun)" stroke-width="2" stroke-linecap="round">' +
                    '<line x1="12" y1="2.2" x2="12" y2="4.6"/><line x1="12" y1="19.4" x2="12" y2="21.8"/>' +
                    '<line x1="2.2" y1="12" x2="4.6" y2="12"/><line x1="19.4" y1="12" x2="21.8" y2="12"/>' +
                    '<line x1="5.1" y1="5.1" x2="6.8" y2="6.8"/><line x1="17.2" y1="17.2" x2="18.9" y2="18.9"/>' +
                    '<line x1="18.9" y1="5.1" x2="17.2" y2="6.8"/><line x1="6.8" y1="17.2" x2="5.1" y2="18.9"/>' +
                    '</g></svg>';
            case 'clear-night':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M19 14.5A7.5 7.5 0 0 1 9.5 5a7.5 7.5 0 1 0 9.5 9.5z" fill="var(--icon-moon)"/>' +
                    '<circle cx="17.5" cy="6.2" r="1.2" fill="var(--icon-sun)"/></svg>';
            case 'partly-cloudy-day':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<circle cx="15" cy="8.5" r="4.2" fill="var(--icon-sun)"/>' +
                    '<path d="M7.5 19h9a3.5 3.5 0 0 0 .4-7 5 5 0 0 0-9.6-1A3.6 3.6 0 0 0 7.5 19z" fill="var(--icon-cloud)"/></svg>';
            case 'partly-cloudy-night':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M19 10.5A4.6 4.6 0 0 1 13.5 5a4.6 4.6 0 1 0 5.5 5.5z" fill="var(--icon-moon)"/>' +
                    '<path d="M7 19h9.2a3.3 3.3 0 0 0 .3-6.6 4.7 4.7 0 0 0-9-1A3.4 3.4 0 0 0 7 19z" fill="var(--icon-cloud-dark)"/></svg>';
            case 'cloudy':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M6.8 18h10.5a3.7 3.7 0 0 0 .4-7.4 5.2 5.2 0 0 0-10-1.1A3.8 3.8 0 0 0 6.8 18z" fill="var(--icon-cloud)"/></svg>';
            case 'fog':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M7 13h10.5a3.2 3.2 0 0 0 .3-6.4 4.5 4.5 0 0 0-8.6-.9A3.3 3.3 0 0 0 7 13z" fill="var(--icon-cloud)"/>' +
                    '<line x1="4" y1="16.2" x2="20" y2="16.2" stroke="var(--icon-cloud)" stroke-width="1.9" stroke-linecap="round"/>' +
                    '<line x1="6" y1="19.6" x2="18" y2="19.6" stroke="var(--icon-cloud-dark)" stroke-width="1.9" stroke-linecap="round"/></svg>';
            case 'drizzle':
            case 'rain':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M6.8 14.5h10.5a3.4 3.4 0 0 0 .3-6.8 4.8 4.8 0 0 0-9.2-1A3.5 3.5 0 0 0 6.8 14.5z" fill="var(--icon-cloud)"/>' +
                    '<g stroke="var(--icon-rain)" stroke-width="1.9" stroke-linecap="round">' +
                    '<line x1="8.5" y1="17" x2="7.5" y2="20.2"/><line x1="12.5" y1="17" x2="11.5" y2="20.8"/>' +
                    '<line x1="16.5" y1="17" x2="15.5" y2="20.2"/></g></svg>';
            case 'heavy-rain':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M6.6 13.8h10.8a3.4 3.4 0 0 0 .3-6.8 4.8 4.8 0 0 0-9.2-1A3.5 3.5 0 0 0 6.6 13.8z" fill="var(--icon-cloud-dark)"/>' +
                    '<g stroke="var(--icon-rain)" stroke-width="2" stroke-linecap="round">' +
                    '<line x1="7.5" y1="16.2" x2="6" y2="21"/><line x1="11.8" y1="16.2" x2="10.3" y2="21.5"/>' +
                    '<line x1="16.2" y1="16.2" x2="14.7" y2="21"/></g></svg>';
            case 'thunderstorm':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M6.6 13.6h10.8a3.3 3.3 0 0 0 .3-6.6 4.7 4.7 0 0 0-9-1A3.4 3.4 0 0 0 6.6 13.6z" fill="var(--icon-cloud-dark)"/>' +
                    '<polygon points="12.6,12.5 9.2,17.2 12.1,17.2 10.8,21.8 15.8,16 12.7,16" fill="var(--icon-sun)"/></svg>';
            case 'snow':
                return '<svg width="' + s + '" height="' + s + '" viewBox="0 0 24 24" aria-hidden="true">' +
                    '<path d="M6.8 14.2h10.5a3.3 3.3 0 0 0 .3-6.6 4.7 4.7 0 0 0-9-1A3.4 3.4 0 0 0 6.8 14.2z" fill="var(--icon-cloud)"/>' +
                    '<circle cx="8.4" cy="17.8" r="1.4" fill="var(--icon-snow)"/>' +
                    '<circle cx="12.2" cy="19.6" r="1.5" fill="var(--icon-rain)"/>' +
                    '<circle cx="16.1" cy="17.8" r="1.4" fill="var(--icon-snow)"/></svg>';
            default:
                return getWeatherSvg('partly-cloudy-day', s);
        }
    }

    function tempToColor(tempC) {
        if (tempC <= -5) return '#4d8ef7';
        if (tempC <= 5) return '#5ac8fa';
        if (tempC <= 14) return '#65d6a6';
        if (tempC <= 22) return '#f6d55c';
        if (tempC <= 30) return '#ff9f0a';
        return '#ff453a';
    }

    function activeSceneKey() {
        if (state.previewScene) return state.previewScene;
        if (state.weather && state.weather.Current) return state.weather.Current.SceneKey || 'clear-day';
        return 'clear-day';
    }

    function applyThemeForUi() {
        var mode = (state.config && state.config.ThemeMode) ? state.config.ThemeMode : 'system';
        var useLight;
        if (mode === 'light') {
            useLight = true;
        } else if (mode === 'dark') {
            useLight = false;
        } else {
            useLight = !!state.systemLightTheme;
        }
        document.body.className = useLight ? 'win11-light' : 'win11-dark';
        weatherFx.setLightTheme(useLight);
    }

    function syncCanvasScene() {
        var sk = activeSceneKey();
        var h = 12;
        if (state.previewScene) {
            for (var i = 0; i < SCENE_PRESETS.length; i++) {
                if (SCENE_PRESETS[i].key === state.previewScene) {
                    if (typeof SCENE_PRESETS[i].hour === 'number') h = SCENE_PRESETS[i].hour;
                    break;
                }
            }
        } else if (state.weather && state.weather.Current) {
            h = state.weather.Current.LocalHour;
        }
        weatherFx.setScene(sk, h);
        applyThemeForUi();
    }

    function syncCardGeometry() {
        if (!weatherFx.needsCardRects()) {
            weatherFx.updateCardRects([]);
            return;
        }
        var cards = document.querySelectorAll('.scroll-container .fluent-card');
        var fxRects = [];
        var vh = window.innerHeight || 640;
        var clipTop = topbar ? topbar.getBoundingClientRect().bottom : 0;

        for (var i = 0; i < cards.length; i++) {
            var r = cards[i].getBoundingClientRect();
            if (r.width <= 0 || r.height <= 0 || r.bottom <= clipTop || r.top >= vh) continue;
            if (r.top > Math.max(40, clipTop) && r.top < vh) {
                fxRects.push({ left: r.left, right: r.right, top: r.top });
            }
        }
        weatherFx.updateCardRects(fxRects);
        var hb = hourlyCard ? hourlyCard.getBoundingClientRect().top : (window.innerHeight * 0.72);
        weatherFx.setHeroBottom(Math.max(48, hb));
    }

    // Unified single-RAF loop with adaptive frame pacing
    function ensureLoop() {
        if (!state.paused && state.rafId === null) {
            state.lastRenderTs = 0;
            state.rafId = requestAnimationFrame(tick);
        }
    }

    function stopLoop() {
        if (state.rafId !== null) {
            cancelAnimationFrame(state.rafId);
            state.rafId = null;
        }
        state.lastRenderTs = 0;
    }

    function startReveal(target, durationMs) {
        state.revealFrom = state.reveal;
        state.revealTarget = target;
        state.revealDurationMs = durationMs;
        state.revealStartTs = performance.now();
        ensureLoop();
    }

    function tick(ts) {
        state.rafId = null;
        if (state.paused) return;

        var highFps = Math.abs(state.reveal - state.revealTarget) > 0.001 ||
            state.hiding || weatherFx.isHighMotionScene();
        if (!highFps && state.lastRenderTs && (ts - state.lastRenderTs) < 31) {
            state.rafId = requestAnimationFrame(tick);
            return;
        }

        var dt = state.lastRenderTs ? (ts - state.lastRenderTs) / 1000 : 0.016;
        state.lastRenderTs = ts;
        if (dt > 0.05) dt = 0.05;
        if (dt < 0) dt = 0;

        // Smooth reveal animation (0 -> 1 cubic-out on show, 1 -> 0 ease-out on hide)
        if (Math.abs(state.reveal - state.revealTarget) > 0.001) {
            var p = Math.min(1.0, (ts - state.revealStartTs) / Math.max(1, state.revealDurationMs));
            var eased = state.revealTarget > state.revealFrom
                ? (1.0 - Math.pow(1.0 - p, 3.0))
                : p;
            state.reveal = state.revealFrom + (state.revealTarget - state.revealFrom) * eased;
            if (p >= 1.0) {
                state.reveal = state.revealTarget;
                if (state.hiding && state.reveal <= 0.001) {
                    state.hiding = false;
                    postToHost({ type: 'hideComplete' });
                }
            }
        } else if (state.hiding && state.revealTarget <= 0.001) {
            state.hiding = false;
            postToHost({ type: 'hideComplete' });
        }

        if (appShell && Math.abs(state.reveal - state.lastAppliedReveal) > 0.0005) {
            state.lastAppliedReveal = state.reveal;
            appShell.style.opacity = state.reveal.toFixed(3);
            var dy = (1.0 - state.reveal) * 6.0;
            appShell.style.transform = dy > 0.05 ? ('translateY(' + dy.toFixed(2) + 'px)') : 'none';
        }

        weatherFx.step(dt);
        state.rafId = requestAnimationFrame(tick);
    }

    function renderPreviewStrip() {
        var html = '';
        for (var i = 0; i < SCENE_PRESETS.length; i++) {
            var p = SCENE_PRESETS[i];
            var active = (state.previewScene === p.key) ? ' active' : '';
            html += '<button class="scene-pill' + active + '" data-scene="' + (p.key || '') + '">' + p.label + '</button>';
        }
        previewStrip.innerHTML = html;

        var btns = previewStrip.querySelectorAll('.scene-pill');
        for (var j = 0; j < btns.length; j++) {
            btns[j].addEventListener('click', function () {
                var sk = this.getAttribute('data-scene');
                state.previewScene = sk ? sk : null;
                renderPreviewStrip();
                syncCanvasScene();
                postToHost({
                    type: 'previewSceneChanged',
                    scene: state.previewScene || '',
                    label: state.previewScene ? this.textContent : ''
                });
                previewToggleBtn.classList.toggle('active', !!state.previewScene || previewDrawer.classList.contains('open'));
            });
        }
    }

    function renderSavedCities() {
        var list = (state.config && state.config.SavedCities) ? state.config.SavedCities : [];
        var cur = (state.config && state.config.CurrentCity) ? state.config.CurrentCity : null;
        if (!list.length) {
            savedCitiesList.innerHTML = '<div class="empty-hint">暂无保存的城市</div>';
            return;
        }
        var html = '';
        for (var i = 0; i < list.length; i++) {
            var c = list[i];
            var isCur = cur && Math.abs(cur.Latitude - c.Latitude) < 0.08 && Math.abs(cur.Longitude - c.Longitude) < 0.08;
            var sub = [c.Admin, c.Country].filter(Boolean).join(' · ');
            html += '<div class="city-row' + (isCur ? ' active' : '') + '" data-idx="' + i + '">' +
                '<div class="city-row-main">' +
                '<span class="city-row-name">' + escapeHtml(c.Name) + (isCur ? ' ✓' : '') + '</span>' +
                (sub ? '<span class="city-row-sub">' + escapeHtml(sub) + '</span>' : '') +
                '</div>' +
                (list.length > 1 ? '<button class="city-del-btn" data-del-idx="' + i + '" title="删除">×</button>' : '') +
                '</div>';
        }
        savedCitiesList.innerHTML = html;

        var rows = savedCitiesList.querySelectorAll('.city-row');
        for (var r = 0; r < rows.length; r++) {
            rows[r].addEventListener('click', function (ev) {
                if (ev.target && ev.target.getAttribute('data-del-idx') !== null) return;
                var idx = parseInt(this.getAttribute('data-idx'), 10);
                var chosen = list[idx];
                if (!chosen) return;
                cityDrawer.classList.remove('open');
                if (hasHost) {
                    postToHost({ type: 'selectCity', city: chosen });
                } else {
                    state.config.CurrentCity = chosen;
                    state.weather.City = chosen;
                    renderAll();
                    showToast('预览模式已切换至 ' + chosen.Name);
                }
            });
        }

        var dels = savedCitiesList.querySelectorAll('.city-del-btn');
        for (var d = 0; d < dels.length; d++) {
            dels[d].addEventListener('click', function (ev) {
                ev.stopPropagation();
                var idx = parseInt(this.getAttribute('data-del-idx'), 10);
                var target = list[idx];
                if (!target) return;
                postToHost({ type: 'removeCity', city: target });
            });
        }
    }

    function renderSearchResults(results) {
        if (!results || !results.length) {
            searchResultsSection.style.display = 'block';
            searchResultsList.innerHTML = '<div class="empty-hint">未找到匹配城市</div>';
            return;
        }
        searchResultsSection.style.display = 'block';
        var html = '';
        for (var i = 0; i < results.length; i++) {
            var c = results[i];
            var sub = [c.Admin, c.Country].filter(Boolean).join(' · ');
            html += '<div class="city-row" data-sidx="' + i + '">' +
                '<div class="city-row-main">' +
                '<span class="city-row-name">' + escapeHtml(c.Name) + '</span>' +
                (sub ? '<span class="city-row-sub">' + escapeHtml(sub) + '</span>' : '') +
                '</div></div>';
        }
        searchResultsList.innerHTML = html;

        var rows = searchResultsList.querySelectorAll('.city-row');
        for (var r = 0; r < rows.length; r++) {
            rows[r].addEventListener('click', function () {
                var idx = parseInt(this.getAttribute('data-sidx'), 10);
                var chosen = results[idx];
                if (!chosen) return;
                citySearchInput.value = '';
                searchResultsSection.style.display = 'none';
                cityDrawer.classList.remove('open');
                postToHost({ type: 'addCity', city: chosen });
            });
        }
    }

    function renderAll() {
        unitToggleBtn.textContent = (state.config && state.config.UseFahrenheit) ? '°F' : '°C';
        renderSavedCities();

        var w = state.weather;
        if (!w || !w.Current) return;

        var cur = w.Current;
        topbarCityName.textContent = w.City ? w.City.Name : '--';
        document.getElementById('hero-city').textContent = w.City ? w.City.Name : '--';
        document.getElementById('hero-temp').textContent = fmtTemp(cur.Temperature);
        document.getElementById('hero-condition').textContent = cur.ConditionText;

        var todayMax = w.Daily && w.Daily.length ? w.Daily[0].TempMax : cur.Temperature;
        var todayMin = w.Daily && w.Daily.length ? w.Daily[0].TempMin : cur.Temperature;
        document.getElementById('hero-hilow').textContent = '最高 ' + fmtTemp(todayMax) + '   最低 ' + fmtTemp(todayMin);

        var metaHtml = '';
        if (w.UpdatedAt) {
            metaHtml += '<span>更新于 ' + escapeHtml(w.UpdatedAt) + '</span>';
        }
        if (w.IsCached) {
            metaHtml += '<span class="badge-chip">缓存</span>';
        }
        document.getElementById('hero-meta').innerHTML = metaHtml;

        syncCanvasScene();
        renderHourly(w.Hourly || []);
        renderDaily(w.Daily || [], cur.Temperature);
        renderAqi(cur);
        renderBento(cur, w.Daily && w.Daily.length ? w.Daily[0] : null);
        syncCardGeometry();
    }

    function renderHourly(hourly) {
        var html = '';
        for (var i = 0; i < hourly.length; i++) {
            var item = hourly[i];
            var prob = item.PrecipProb >= 15 ? (item.PrecipProb + '%') : '';
            html += '<div class="hourly-item' + (i === 0 ? ' now' : '') + '">' +
                '<div class="hourly-time">' + escapeHtml(item.HourLabel) + '</div>' +
                '<div class="hourly-icon-wrap">' + getWeatherSvg(item.IconKey, 22) + '</div>' +
                '<div class="hourly-prob">' + prob + '</div>' +
                '<div class="hourly-temp">' + fmtTemp(item.Temperature) + '</div>' +
                '</div>';
        }
        document.getElementById('hourly-strip').innerHTML = html;
    }

    function renderDaily(daily, currentTempC) {
        if (!daily.length) {
            document.getElementById('daily-list').innerHTML = '';
            return;
        }
        var weekMin = Infinity;
        var weekMax = -Infinity;
        var i;
        for (i = 0; i < daily.length; i++) {
            if (daily[i].TempMin < weekMin) weekMin = daily[i].TempMin;
            if (daily[i].TempMax > weekMax) weekMax = daily[i].TempMax;
        }
        var span = Math.max(1, weekMax - weekMin);

        var html = '';
        for (i = 0; i < daily.length; i++) {
            var d = daily[i];
            var leftPct = ((d.TempMin - weekMin) / span) * 100;
            var widthPct = Math.max(6, ((d.TempMax - d.TempMin) / span) * 100);
            var barGrad = 'linear-gradient(90deg, ' + tempToColor(d.TempMin) + ', ' + tempToColor(d.TempMax) + ')';
            var prob = d.PrecipProbMax >= 20 ? ('<span class="daily-prob">' + d.PrecipProbMax + '%</span>') : '';
            var dotHtml = '';
            if (i === 0) {
                var dotPct = Math.max(0, Math.min(100, ((currentTempC - weekMin) / span) * 100));
                dotHtml = '<div class="temp-now-dot" style="left:' + dotPct.toFixed(1) + '%;"></div>';
            }
            var expandedCls = (state.expandedDayIndex === i) ? ' expanded' : '';

            html += '<div class="daily-item' + expandedCls + '" data-day-idx="' + i + '">' +
                '<div class="daily-row">' +
                '<div class="daily-day-col"><span class="daily-day">' + escapeHtml(d.DayLabel) + '</span>' +
                '<span class="daily-date">' + escapeHtml(d.DateShort) + '</span></div>' +
                '<div class="daily-icon-col">' + getWeatherSvg(d.IconKey, 20) + prob + '</div>' +
                '<div class="daily-min">' + fmtTemp(d.TempMin) + '</div>' +
                '<div class="temp-bar-track">' +
                '<div class="temp-bar-fill" style="left:' + leftPct.toFixed(1) + '%;width:' + widthPct.toFixed(1) + '%;background:' + barGrad + ';"></div>' +
                dotHtml + '</div>' +
                '<div class="daily-max">' + fmtTemp(d.TempMax) + '</div>' +
                '</div>' +
                '<div class="daily-detail">' +
                '<div class="daily-detail-pair"><span>天气</span><span>' + escapeHtml(d.ConditionText) + '</span></div>' +
                '<div class="daily-detail-pair"><span>降水量</span><span>' + d.PrecipSum.toFixed(1) + ' mm</span></div>' +
                '<div class="daily-detail-pair"><span>最大风速</span><span>' + d.WindSpeedMax.toFixed(1) + ' km/h</span></div>' +
                '<div class="daily-detail-pair"><span>最高紫外线</span><span>' + d.UvMax.toFixed(1) + '</span></div>' +
                '<div class="daily-detail-pair"><span>日出</span><span>' + escapeHtml(d.Sunrise || '--:--') + '</span></div>' +
                '<div class="daily-detail-pair"><span>日落</span><span>' + escapeHtml(d.Sunset || '--:--') + '</span></div>' +
                '</div></div>';
        }
        var dailyList = document.getElementById('daily-list');
        dailyList.innerHTML = html;

        var rows = dailyList.querySelectorAll('.daily-row');
        for (var r = 0; r < rows.length; r++) {
            rows[r].addEventListener('click', function () {
                var parent = this.parentNode;
                var idx = parseInt(parent.getAttribute('data-day-idx'), 10);
                var prevIdx = state.expandedDayIndex;
                if (prevIdx >= 0 && prevIdx !== idx) {
                    var prevEl = dailyList.querySelector('.daily-item[data-day-idx="' + prevIdx + '"]');
                    if (prevEl) prevEl.classList.remove('expanded');
                }
                if (prevIdx === idx) {
                    state.expandedDayIndex = -1;
                    parent.classList.remove('expanded');
                } else {
                    state.expandedDayIndex = idx;
                    parent.classList.add('expanded');
                }
                syncCardGeometry();
            });
        }
    }

    function renderAqi(cur) {
        var card = document.getElementById('aqi-card');
        if (cur.Aqi === null || cur.Aqi === undefined) {
            card.style.display = 'none';
            return;
        }
        card.style.display = 'block';
        document.getElementById('aqi-value').textContent = cur.Aqi;
        document.getElementById('aqi-level').textContent = cur.AqiLabel || '';
        document.getElementById('aqi-pm').textContent =
            (cur.Pm25 !== null && cur.Pm25 !== undefined) ? ('PM2.5 ' + cur.Pm25.toFixed(1) + ' μg/m³') : '';
        var pct = Math.max(2, Math.min(98, (cur.Aqi / 300) * 100));
        document.getElementById('aqi-dot').style.left = pct.toFixed(1) + '%';
        document.getElementById('aqi-desc').textContent = getAqiTip(cur.Aqi);
    }

    function buildSolarArcSvg(sunrise, sunset, localHour) {
        var riseMin = parseMinutes(sunrise);
        var setMin = parseMinutes(sunset);
        var nowMin = localHour * 60 + new Date().getMinutes();
        var progress = 0.5;
        var isDay = true;
        if (riseMin >= 0 && setMin > riseMin) {
            if (nowMin < riseMin) { progress = 0; isDay = false; }
            else if (nowMin > setMin) { progress = 1; isDay = false; }
            else { progress = (nowMin - riseMin) / (setMin - riseMin); }
        }
        var theta = Math.PI - progress * Math.PI;
        var cx = 66, cy = 44, rx = 50, ry = 32;
        var sunX = cx + Math.cos(theta) * rx;
        var sunY = cy - Math.sin(theta) * ry;

        return '<svg width="132" height="52" viewBox="0 0 132 52" aria-hidden="true">' +
            '<line x1="8" y1="44" x2="124" y2="44" stroke="var(--svg-track)" stroke-width="1.2"/>' +
            '<path d="M 16 44 A 50 32 0 0 1 116 44" fill="none" stroke="var(--svg-track)" stroke-width="2" stroke-dasharray="3 3"/>' +
            (isDay
                ? '<circle cx="' + sunX.toFixed(1) + '" cy="' + sunY.toFixed(1) + '" r="8" fill="rgba(245,158,11,0.24)"/>' +
                  '<circle cx="' + sunX.toFixed(1) + '" cy="' + sunY.toFixed(1) + '" r="4.2" fill="var(--icon-sun)"/>'
                : '<circle cx="' + sunX.toFixed(1) + '" cy="' + sunY.toFixed(1) + '" r="3.5" fill="var(--icon-moon)"/>') +
            '</svg>';
    }

    function buildCompassSvg(deg) {
        return '<svg width="56" height="56" viewBox="0 0 60 60" aria-hidden="true">' +
            '<circle cx="30" cy="30" r="24" fill="transparent" stroke="var(--svg-track)" stroke-width="1.5"/>' +
            '<text x="30" y="12" text-anchor="middle" fill="var(--text-secondary)" font-size="8" font-weight="600">北</text>' +
            '<text x="30" y="54" text-anchor="middle" fill="var(--text-muted)" font-size="7.5">南</text>' +
            '<text x="10" y="32.5" text-anchor="middle" fill="var(--text-muted)" font-size="7.5">西</text>' +
            '<text x="50" y="32.5" text-anchor="middle" fill="var(--text-muted)" font-size="7.5">东</text>' +
            '<g transform="rotate(' + (deg % 360) + ' 30 30)">' +
            '<polygon points="30,13 33.2,30 30,27 26.8,30" fill="var(--accent)"/>' +
            '<line x1="30" y1="27" x2="30" y2="42" stroke="var(--svg-ink)" stroke-width="2" stroke-linecap="round" opacity="0.45"/>' +
            '</g></svg>';
    }

    function buildPressureGaugeSvg(hpa) {
        var norm = Math.max(0, Math.min(1, (hpa - 965) / 85));
        var startA = -215 * Math.PI / 180;
        var endA = 35 * Math.PI / 180;
        var angle = startA + norm * (endA - startA);
        var cx = 30, cy = 30, r = 21;
        var px = cx + Math.cos(angle) * r;
        var py = cy + Math.sin(angle) * r;
        return '<svg width="56" height="52" viewBox="0 0 60 56" aria-hidden="true">' +
            '<path d="M 12.8 42 A 21 21 0 1 1 47.2 42" fill="none" stroke="var(--svg-track)" stroke-width="4" stroke-linecap="round"/>' +
            '<circle cx="' + px.toFixed(1) + '" cy="' + py.toFixed(1) + '" r="3.8" fill="var(--accent)"/>' +
            '</svg>';
    }

    function renderBento(cur, today) {
        var feelsDiff = cur.ApparentTemperature - cur.Temperature;
        var feelsTip = Math.abs(feelsDiff) < 1.2 ? '与实际温度基本一致'
            : (feelsDiff > 0 ? '湿度或阳光使体感更暖' : '风力使体感略凉');

        var uvInfo = getUvInfo(cur.UvIndex);
        var uvPct = Math.max(3, Math.min(97, (cur.UvIndex / 11) * 100));

        var visTip = cur.VisibilityKm >= 10 ? '视野非常清晰'
            : (cur.VisibilityKm >= 5 ? '能见度较好' : '能见度较低，出行注意安全');

        var pressureTip = cur.Pressure > 1020 ? '高气压，天气趋于稳定'
            : (cur.Pressure < 1005 ? '低气压，注意天气变化' : '气压处于正常范围');

        var sunrise = (today && today.Sunrise) ? today.Sunrise : '--:--';
        var sunset = (today && today.Sunset) ? today.Sunset : '--:--';

        var precipTip = cur.Precipitation > 0
            ? '当前有降水活动'
            : (today && today.PrecipSum > 0 ? ('今日预计 ' + today.PrecipSum.toFixed(1) + ' mm') : '今日无明显降水');

        var html = '' +
            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M14 14.76V3.5a2.5 2.5 0 0 0-5 0v11.26a4.5 4.5 0 1 0 5 0z"/></svg><span>体感温度</span></div>' +
            '<div class="metric-value">' + fmtTemp(cur.ApparentTemperature) + '</div>' +
            '<div class="metric-footer">' + feelsTip + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2"/></svg><span>紫外线指数</span></div>' +
            '<div class="metric-value">' + cur.UvIndex.toFixed(1) + '</div>' +
            '<div class="metric-sub">' + uvInfo.label + '</div>' +
            '<div class="gradient-bar-track uv-bar"><div class="bar-dot" style="left:' + uvPct.toFixed(1) + '%;"></div></div>' +
            '<div class="metric-footer" style="padding-top:2px;">' + uvInfo.tip + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 2.69l5.66 5.66a8 8 0 1 1-11.31 0z"/></svg><span>湿度</span></div>' +
            '<div class="metric-value">' + cur.Humidity + '<span class="metric-unit">%</span></div>' +
            '<div class="metric-footer">当前露点温度约 ' + fmtTemp(cur.DewPoint) + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M9.59 4.59A2 2 0 1 1 11 8H2m10.59 11.41A2 2 0 1 0 14 16H2m15.73-8.27A2.5 2.5 0 1 1 19.5 12H2"/></svg><span>风力风向</span></div>' +
            '<div class="compass-wrap"><div>' +
            '<div class="metric-value" style="font-size:21px;">' + cur.WindSpeed.toFixed(0) + '<span class="metric-unit">km/h</span></div>' +
            '<div class="metric-sub">' + getWindDirectionText(cur.WindDirection) + ' ' + getBeaufortScale(cur.WindSpeed) + '</div>' +
            '</div>' + buildCompassSvg(cur.WindDirection) + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M17 18a5 5 0 0 0-10 0"/><line x1="12" y1="2" x2="12" y2="9"/><line x1="1" y1="18" x2="23" y2="18"/></svg><span>日出 / 日落</span></div>' +
            '<div class="metric-value" style="font-size:22px;">' + escapeHtml(sunrise) + '</div>' +
            '<div class="arc-wrap">' + buildSolarArcSvg(sunrise, sunset, cur.LocalHour) + '</div>' +
            '<div class="metric-footer" style="padding-top:0;">日落：' + escapeHtml(sunset) + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="9"/><path d="M12 12l4-3"/></svg><span>气压</span></div>' +
            '<div class="compass-wrap"><div>' +
            '<div class="metric-value" style="font-size:21px;">' + Math.round(cur.Pressure) + '<span class="metric-unit">hPa</span></div>' +
            '<div class="metric-footer" style="padding-top:4px;">' + pressureTip + '</div>' +
            '</div>' + buildPressureGaugeSvg(cur.Pressure) + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/><circle cx="12" cy="12" r="3"/></svg><span>能见度</span></div>' +
            '<div class="metric-value">' + cur.VisibilityKm.toFixed(1) + '<span class="metric-unit">km</span></div>' +
            '<div class="metric-footer">' + visTip + '</div></div>' +

            '<div class="fluent-card">' +
            '<div class="card-header"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20 16.58A5 5 0 0 0 18 7h-1.26A8 8 0 1 0 4 15.25"/><line x1="8" y1="16" x2="8" y2="20"/><line x1="12" y1="18" x2="12" y2="22"/><line x1="16" y1="16" x2="16" y2="20"/></svg><span>降水量</span></div>' +
            '<div class="metric-value">' + cur.Precipitation.toFixed(1) + '<span class="metric-unit">mm</span></div>' +
            '<div class="metric-footer">' + precipTip + '</div></div>';

        document.getElementById('bento-grid').innerHTML = html;
    }

    // Event wiring
    cityTrigger.addEventListener('click', function () {
        previewDrawer.classList.remove('open');
        previewToggleBtn.classList.toggle('active', !!state.previewScene);
        cityDrawer.classList.toggle('open');
        if (cityDrawer.classList.contains('open')) {
            setTimeout(function () { citySearchInput.focus(); }, 120);
        }
    });

    previewToggleBtn.addEventListener('click', function () {
        cityDrawer.classList.remove('open');
        previewDrawer.classList.toggle('open');
        previewToggleBtn.classList.toggle('active', !!state.previewScene || previewDrawer.classList.contains('open'));
    });

    unitToggleBtn.addEventListener('click', function () {
        if (hasHost) {
            postToHost({ type: 'toggleUnit' });
        } else {
            state.config.UseFahrenheit = !state.config.UseFahrenheit;
            renderAll();
        }
    });

    refreshBtn.addEventListener('click', function () {
        refreshBtn.classList.add('spinning');
        setTimeout(function () { refreshBtn.classList.remove('spinning'); }, 1100);
        if (hasHost) {
            postToHost({ type: 'refresh' });
        } else {
            showToast('预览模式已刷新');
        }
    });

    pinBtn.addEventListener('click', function () {
        state.isPinned = !state.isPinned;
        pinBtn.classList.toggle('active', state.isPinned);
        postToHost({ type: 'setPinned', pinned: state.isPinned });
        showToast(state.isPinned ? '已固定悬浮窗' : '已恢复鼠标离开自动关闭');
    });

    autoLocateBtn.addEventListener('click', function () {
        cityDrawer.classList.remove('open');
        postToHost({ type: 'autoLocate' });
    });

    citySearchInput.addEventListener('input', function () {
        var q = this.value.trim();
        if (state.searchTimer) clearTimeout(state.searchTimer);
        if (!q) {
            searchResultsSection.style.display = 'none';
            return;
        }
        state.searchTimer = setTimeout(function () {
            if (hasHost) {
                postToHost({ type: 'searchCity', query: q });
            }
        }, 220);
    });

    scrollContainer.addEventListener('scroll', function () {
        if (state.scrollRafId !== null) return;
        state.scrollRafId = requestAnimationFrame(function () {
            state.scrollRafId = null;
            var st = scrollContainer.scrollTop;
            topbar.classList.toggle('scrolled', st > 240);
            if (scrollVeil) {
                scrollVeil.style.opacity = Math.min(0.88, Math.max(0, (st - 30) / 240) * 0.88).toFixed(3);
            }
            syncCardGeometry();
        });
    });

    var hourlyStrip = document.getElementById('hourly-strip');
    hourlyStrip.addEventListener('wheel', function (e) {
        if (Math.abs(e.deltaY) > Math.abs(e.deltaX)) {
            hourlyStrip.scrollLeft += e.deltaY * 0.9;
            e.preventDefault();
        }
    }, { passive: false });

    window.addEventListener('resize', function () {
        weatherFx.resize();
        syncCardGeometry();
    });

    if (hasHost) {
        window.chrome.webview.addEventListener('message', function (ev) {
            var msg = ev.data;
            if (typeof msg === 'string') {
                try { msg = JSON.parse(msg); } catch (e) { return; }
            }
            if (!msg || !msg.type) return;

            if (msg.type === 'weatherData' && msg.data) {
                state.weather = msg.data;
                state.config.UseFahrenheit = !!msg.data.UseFahrenheit;
                refreshBtn.classList.remove('spinning');
                renderAll();
            } else if (msg.type === 'configUpdate' && msg.config) {
                state.config = msg.config;
                if (typeof msg.systemLightTheme === 'boolean') {
                    state.systemLightTheme = msg.systemLightTheme;
                }
                unitToggleBtn.textContent = state.config.UseFahrenheit ? '°F' : '°C';
                syncCanvasScene();
                renderSavedCities();
            } else if (msg.type === 'setPreviewScene') {
                state.previewScene = msg.scene || null;
                var presetLabel = '';
                if (state.previewScene) {
                    for (var pi = 0; pi < SCENE_PRESETS.length; pi++) {
                        if (SCENE_PRESETS[pi].key === state.previewScene) {
                            presetLabel = SCENE_PRESETS[pi].label;
                            break;
                        }
                    }
                }
                renderPreviewStrip();
                syncCanvasScene();
                postToHost({
                    type: 'previewSceneChanged',
                    scene: state.previewScene || '',
                    label: presetLabel
                });
                previewToggleBtn.classList.toggle('active', !!state.previewScene || previewDrawer.classList.contains('open'));
            } else if (msg.type === 'beginHide') {
                state.hiding = true;
                startReveal(0.0, 115);
            } else if (msg.type === 'searchResults') {
                if (citySearchInput.value.trim() === (msg.query || '').trim()) {
                    renderSearchResults(msg.results || []);
                }
            } else if (msg.type === 'visibility') {
                if (msg.visible) {
                    state.paused = false;
                    state.hiding = false;
                    state.lastAppliedReveal = -1;
                    weatherFx.resize();
                    syncCardGeometry();
                    weatherFx.step(0);
                    if (msg.animate) {
                        state.reveal = Math.min(state.reveal, 0.05);
                        startReveal(1.0, 140);
                    } else {
                        state.reveal = 1.0;
                        state.revealTarget = 1.0;
                        state.lastAppliedReveal = 1.0;
                        if (appShell) {
                            appShell.style.opacity = '1.0';
                            appShell.style.transform = 'none';
                        }
                    }
                    ensureLoop();
                } else {
                    state.paused = true;
                    state.hiding = false;
                    stopLoop();
                    if (state.scrollRafId !== null) {
                        cancelAnimationFrame(state.scrollRafId);
                        state.scrollRafId = null;
                    }
                    weatherFx.releaseBuffers();
                    scrollContainer.scrollTop = 0;
                    if (scrollVeil) scrollVeil.style.opacity = '0';
                    topbar.classList.remove('scrolled');
                    cityDrawer.classList.remove('open');
                }
            } else if (msg.type === 'statusMessage') {
                refreshBtn.classList.remove('spinning');
                showToast(msg.text, !!msg.isError);
            }
        });
    }

    function loadStandaloneMock() {
        var nowHour = new Date().getHours();
        var hourly = [];
        var icons = ['clear-day', 'clear-day', 'partly-cloudy-day', 'partly-cloudy-day', 'cloudy', 'rain', 'rain', 'cloudy'];
        for (var i = 0; i < 24; i++) {
            var hh = (nowHour + i) % 24;
            var isDay = hh >= 6 && hh < 18;
            hourly.push({
                HourLabel: i === 0 ? '现在' : ((hh < 10 ? '0' : '') + hh + '时'),
                Temperature: 8 + Math.round(Math.sin((i - 3) / 4) * 5),
                IconKey: isDay ? icons[i % icons.length] : 'clear-night',
                PrecipProb: i >= 4 && i <= 7 ? 35 + i * 5 : 0
            });
        }
        state.config.SavedCities = [
            { Name: '北京', Admin: '北京市', Country: '中国', Latitude: 39.9042, Longitude: 116.4074 },
            { Name: '上海', Admin: '上海市', Country: '中国', Latitude: 31.2304, Longitude: 121.4737 }
        ];
        state.weather = {
            City: state.config.SavedCities[0],
            UpdatedAt: '09:00',
            UseFahrenheit: false,
            IsCached: false,
            Current: {
                Temperature: 6.4,
                ApparentTemperature: 4.1,
                Humidity: 46,
                DewPoint: -4.2,
                Pressure: 1024,
                VisibilityKm: 12.4,
                WindSpeed: 13.5,
                WindDirection: 315,
                UvIndex: 3.2,
                Precipitation: 0,
                ConditionText: '大部晴朗',
                SceneKey: 'clear-day',
                IconKey: 'clear-day',
                Aqi: 68,
                Pm25: 24.5,
                AqiLabel: '良',
                LocalHour: 11
            },
            Hourly: hourly,
            Daily: [
                { DayLabel: '今天', DateShort: '12/19', IconKey: 'clear-day', ConditionText: '大部晴朗', TempMin: -2, TempMax: 9, PrecipProbMax: 5, PrecipSum: 0, WindSpeedMax: 18, UvMax: 3.6, Sunrise: '07:28', Sunset: '16:52' },
                { DayLabel: '周日', DateShort: '12/20', IconKey: 'partly-cloudy-day', ConditionText: '多云', TempMin: -1, TempMax: 10, PrecipProbMax: 15, PrecipSum: 0, WindSpeedMax: 14, UvMax: 3.0, Sunrise: '07:29', Sunset: '16:52' },
                { DayLabel: '周一', DateShort: '12/21', IconKey: 'cloudy', ConditionText: '阴', TempMin: 0, TempMax: 7, PrecipProbMax: 25, PrecipSum: 0.2, WindSpeedMax: 21, UvMax: 2.1, Sunrise: '07:29', Sunset: '16:53' },
                { DayLabel: '周二', DateShort: '12/22', IconKey: 'rain', ConditionText: '小雨', TempMin: 1, TempMax: 6, PrecipProbMax: 65, PrecipSum: 3.8, WindSpeedMax: 19, UvMax: 1.5, Sunrise: '07:30', Sunset: '16:53' },
                { DayLabel: '周三', DateShort: '12/23', IconKey: 'snow', ConditionText: '小雪', TempMin: -4, TempMax: 3, PrecipProbMax: 55, PrecipSum: 2.1, WindSpeedMax: 25, UvMax: 1.8, Sunrise: '07:30', Sunset: '16:54' },
                { DayLabel: '周四', DateShort: '12/24', IconKey: 'clear-day', ConditionText: '晴朗', TempMin: -5, TempMax: 4, PrecipProbMax: 0, PrecipSum: 0, WindSpeedMax: 16, UvMax: 3.5, Sunrise: '07:31', Sunset: '16:54' },
                { DayLabel: '周五', DateShort: '12/25', IconKey: 'clear-day', ConditionText: '晴朗', TempMin: -3, TempMax: 7, PrecipProbMax: 0, PrecipSum: 0, WindSpeedMax: 12, UvMax: 3.7, Sunrise: '07:31', Sunset: '16:55' }
            ]
        };
        renderAll();
    }

    renderPreviewStrip();
    ensureLoop();
    if (hasHost) {
        postToHost({ type: 'ready' });
    } else {
        loadStandaloneMock();
    }
})();
