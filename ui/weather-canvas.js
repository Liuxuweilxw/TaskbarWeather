(function (global) {
    'use strict';

    function lerp(a, b, t) {
        return a + (b - a) * t;
    }

    function clamp(v, lo, hi) {
        return v < lo ? lo : (v > hi ? hi : v);
    }

    function lerpRgb(c1, c2, t) {
        return [
            Math.round(lerp(c1[0], c2[0], t)),
            Math.round(lerp(c1[1], c2[1], t)),
            Math.round(lerp(c1[2], c2[2], t))
        ];
    }

    function rgbCss(c, alpha) {
        if (alpha === undefined) {
            return 'rgb(' + c[0] + ',' + c[1] + ',' + c[2] + ')';
        }
        return 'rgba(' + c[0] + ',' + c[1] + ',' + c[2] + ',' + alpha.toFixed(3) + ')';
    }

    function getSkyPalette(sceneKey, localHour) {
        var h = (typeof localHour === 'number') ? localHour : 12;
        if (sceneKey === 'clear-day') {
            if (h >= 5 && h < 8) {
                return [[38, 86, 158], [108, 134, 188], [238, 178, 134]];
            }
            if (h >= 17 && h < 20) {
                return [[34, 72, 142], [112, 108, 158], [234, 148, 108]];
            }
            return [[22, 106, 206], [62, 148, 232], [132, 194, 244]];
        }
        if (sceneKey === 'clear-night') {
            return [[6, 14, 34], [15, 30, 66], [28, 52, 98]];
        }
        if (sceneKey === 'partly-cloudy-day') {
            return [[40, 104, 168], [84, 144, 200], [142, 184, 218]];
        }
        if (sceneKey === 'partly-cloudy-night') {
            return [[12, 22, 46], [26, 42, 76], [46, 68, 104]];
        }
        if (sceneKey === 'cloudy') {
            return [[68, 82, 100], [102, 118, 136], [138, 152, 168]];
        }
        if (sceneKey === 'fog') {
            return [[90, 104, 118], [128, 142, 152], [166, 176, 184]];
        }
        if (sceneKey === 'rain-light') {
            return [[44, 62, 84], [68, 92, 118], [98, 122, 146]];
        }
        if (sceneKey === 'rain-heavy') {
            return [[26, 38, 56], [44, 64, 88], [68, 90, 114]];
        }
        if (sceneKey === 'thunderstorm') {
            return [[18, 22, 40], [32, 38, 64], [52, 58, 92]];
        }
        if (sceneKey === 'snow') {
            return [[64, 98, 132], [104, 140, 174], [162, 190, 212]];
        }
        return [[32, 106, 192], [72, 146, 222], [132, 186, 236]];
    }

    function createCloudSprite(width, height, topRgba, midRgba, botRgba) {
        var c = document.createElement('canvas');
        c.width = width;
        c.height = height;
        var ctx = c.getContext('2d');

        var puffs = [
            { x: 0.22, y: 0.62, r: 0.28 },
            { x: 0.38, y: 0.48, r: 0.33 },
            { x: 0.56, y: 0.42, r: 0.36 },
            { x: 0.72, y: 0.55, r: 0.30 },
            { x: 0.48, y: 0.64, r: 0.32 },
            { x: 0.82, y: 0.64, r: 0.22 },
            { x: 0.14, y: 0.68, r: 0.20 }
        ];

        for (var i = 0; i < puffs.length; i++) {
            var p = puffs[i];
            var px = p.x * width;
            var py = p.y * height;
            var pr = p.r * height * 1.15;
            var grad = ctx.createRadialGradient(px, py - pr * 0.22, pr * 0.1, px, py, pr);
            grad.addColorStop(0, topRgba);
            grad.addColorStop(0.55, midRgba);
            grad.addColorStop(1, botRgba);
            ctx.fillStyle = grad;
            ctx.beginPath();
            ctx.arc(px, py, pr, 0, Math.PI * 2);
            ctx.fill();
        }
        return c;
    }

    function createMoonSprite(size) {
        var c = document.createElement('canvas');
        c.width = size;
        c.height = size;
        var ctx = c.getContext('2d');
        var cx = size * 0.5;
        var cy = size * 0.5;
        var r = size * 0.34;

        var mg = ctx.createRadialGradient(cx - r * 0.25, cy - r * 0.25, r * 0.1, cx, cy, r);
        mg.addColorStop(0, 'rgba(255, 252, 235, 0.98)');
        mg.addColorStop(1, 'rgba(210, 224, 250, 0.88)');
        ctx.fillStyle = mg;
        ctx.beginPath();
        ctx.arc(cx, cy, r, 0, Math.PI * 2);
        ctx.fill();

        ctx.globalCompositeOperation = 'destination-out';
        ctx.beginPath();
        ctx.arc(cx + r * 0.42, cy - r * 0.22, r * 0.86, 0, Math.PI * 2);
        ctx.fill();
        ctx.globalCompositeOperation = 'source-over';
        return c;
    }

    function createSnowSprite(size, icyBlue) {
        var c = document.createElement('canvas');
        c.width = size;
        c.height = size;
        var ctx = c.getContext('2d');
        var half = size * 0.5;
        var g = ctx.createRadialGradient(half, half, 0, half, half, half);
        if (icyBlue) {
            g.addColorStop(0, 'rgba(255,255,255,0.96)');
            g.addColorStop(0.55, 'rgba(96,168,232,0.60)');
            g.addColorStop(1, 'rgba(96,168,232,0)');
        } else {
            g.addColorStop(0, 'rgba(255,255,255,1.0)');
            g.addColorStop(0.55, 'rgba(236,246,255,0.55)');
            g.addColorStop(1, 'rgba(230,242,255,0)');
        }
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, size, size);
        return c;
    }

    function createFogBandSprite(height) {
        var c = document.createElement('canvas');
        c.width = 1;
        c.height = height;
        var ctx = c.getContext('2d');
        var g = ctx.createLinearGradient(0, 0, 0, height);
        g.addColorStop(0, 'rgba(220,228,236,0)');
        g.addColorStop(0.5, 'rgba(225,233,240,1.0)');
        g.addColorStop(1, 'rgba(220,228,236,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, 1, height);
        return c;
    }

    function createMoonGlowSprite(size) {
        var c = document.createElement('canvas');
        c.width = size;
        c.height = size;
        var ctx = c.getContext('2d');
        var half = size * 0.5;
        var g = ctx.createRadialGradient(half, half, size * 0.048, half, half, half);
        g.addColorStop(0, 'rgba(205, 224, 255, 0.34)');
        g.addColorStop(0.5, 'rgba(130, 168, 232, 0.12)');
        g.addColorStop(1, 'rgba(100, 140, 220, 0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, size, size);
        return c;
    }

    function createSunSprites(isGolden) {
        var coreColor = isGolden ? '255, 226, 178' : '255, 248, 220';
        var haloColor = isGolden ? '255, 196, 120' : '255, 236, 168';

        var outerCanvas = document.createElement('canvas');
        outerCanvas.width = 256;
        outerCanvas.height = 256;
        var oCtx = outerCanvas.getContext('2d');
        var outer = oCtx.createRadialGradient(128, 128, 3, 128, 128, 128);
        outer.addColorStop(0, 'rgba(' + coreColor + ',0.48)');
        outer.addColorStop(0.24, 'rgba(' + haloColor + ',0.22)');
        outer.addColorStop(0.62, 'rgba(' + haloColor + ',0.05)');
        outer.addColorStop(1, 'rgba(' + haloColor + ',0)');
        oCtx.fillStyle = outer;
        oCtx.fillRect(0, 0, 256, 256);

        var raysCanvas = document.createElement('canvas');
        raysCanvas.width = 512;
        raysCanvas.height = 512;
        var rCtx = raysCanvas.getContext('2d');
        rCtx.translate(256, 256);
        var rayCount = 9;
        var rayLen = 256;
        for (var i = 0; i < rayCount; i++) {
            var angle = (i / rayCount) * Math.PI * 2;
            var spread = 0.11 + (i % 2) * 0.045;
            var rg = rCtx.createLinearGradient(0, 0, Math.cos(angle) * rayLen, Math.sin(angle) * rayLen);
            rg.addColorStop(0, 'rgba(' + coreColor + ',0.09)');
            rg.addColorStop(0.45, 'rgba(' + haloColor + ',0.03)');
            rg.addColorStop(1, 'rgba(' + haloColor + ',0)');
            rCtx.fillStyle = rg;
            rCtx.beginPath();
            rCtx.moveTo(0, 0);
            rCtx.lineTo(Math.cos(angle - spread) * rayLen, Math.sin(angle - spread) * rayLen);
            rCtx.lineTo(Math.cos(angle + spread) * rayLen, Math.sin(angle + spread) * rayLen);
            rCtx.closePath();
            rCtx.fill();
        }

        var discCanvas = document.createElement('canvas');
        discCanvas.width = 96;
        discCanvas.height = 96;
        var dCtx = discCanvas.getContext('2d');
        var disc = dCtx.createRadialGradient(48, 48, 3, 48, 48, 48);
        disc.addColorStop(0, 'rgba(255,255,252,0.90)');
        disc.addColorStop(0.55, 'rgba(' + coreColor + ',0.42)');
        disc.addColorStop(1, 'rgba(' + haloColor + ',0)');
        dCtx.fillStyle = disc;
        dCtx.fillRect(0, 0, 96, 96);

        return {
            outerGlow: outerCanvas,
            rays: raysCanvas,
            disc: discCanvas,
            coreColor: coreColor
        };
    }

    function WeatherCanvasEngine(bgOrOverlayCanvas, overlayOrOptions, maybeOptions) {
        var bgCanvas;
        var overlayCanvas;
        var options;
        if (overlayOrOptions && typeof overlayOrOptions.getContext === 'function') {
            bgCanvas = bgOrOverlayCanvas;
            overlayCanvas = overlayOrOptions;
            options = maybeOptions || {};
        } else {
            bgCanvas = null;
            overlayCanvas = bgOrOverlayCanvas;
            options = overlayOrOptions || {};
        }

        this.drawSky = (options.drawSky !== undefined) ? !!options.drawSky : true;
        this.isLightUi = true;

        this.overlayCanvas = overlayCanvas;
        this.overlayCtx = overlayCanvas ? overlayCanvas.getContext('2d') : null;

        this.fxCanvas = bgCanvas || ((this.drawSky && overlayCanvas) ? overlayCanvas : document.createElement('canvas'));
        this.ctx = this.fxCanvas.getContext('2d');

        this.width = 400;
        this.height = 640;
        this.bgDpr = 1;
        this.overlayDpr = 1;
        this._cachedSkyGrad = null;
        this._skyGradDirty = true;
        this._paletteChangedThisFrame = false;
        this._overlayWasDrawn = true;
        this._starBuckets = [[], [], [], [], [], [], [], []];
        this._rainBuckets = [[], [], [], [], [], []];

        this.sceneKey = 'clear-day';
        this.localHour = 12;
        this.time = 0;

        this.currentPalette = getSkyPalette('clear-day', 12);
        this.fromPalette = this.currentPalette;
        this.targetPalette = this.currentPalette;
        this.paletteT = 1.0;

        this.cardRects = [];
        this.heroBottomY = 470;

        this.cloudLight = createCloudSprite(320, 140,
            'rgba(255,255,255,0.50)', 'rgba(235,244,255,0.24)', 'rgba(220,235,255,0)');
        this.cloudSoft = createCloudSprite(320, 140,
            'rgba(230,238,248,0.42)', 'rgba(182,198,218,0.22)', 'rgba(160,178,202,0)');
        this.cloudDark = createCloudSprite(340, 150,
            'rgba(104,120,144,0.52)', 'rgba(56,68,90,0.34)', 'rgba(40,48,68,0)');
        this.cloudStorm = createCloudSprite(360, 160,
            'rgba(78,86,118,0.62)', 'rgba(36,40,66,0.42)', 'rgba(24,26,48,0)');
        this.moonSprite = createMoonSprite(128);
        this.moonGlowSprite = createMoonGlowSprite(256);
        this.snowSpriteWhite = createSnowSprite(32, false);
        this.snowSpriteLightCard = createSnowSprite(32, true);
        this.fogSprite = createFogBandSprite(128);
        this.sunSpritesNormal = createSunSprites(false);
        this.sunSpritesGolden = createSunSprites(true);

        this.stars = [];
        this.clouds = [];
        this.raindrops = [];
        this.splashes = [];
        this.snowflakes = [];
        this.motes = [];
        this.fogBands = [];
        this.shootingStar = null;
        this.shootingTimer = 3.2;

        this.lightningTimer = 2.6;
        this.lightningFlash = 0;
        this.lightningCloudGlow = 0;
        this.lightningBolt = null;
        this.lightningBoltLife = 0;
        this.lightningFlickerQueue = [];

        this.resize();
        this._initParticles();
    }

    WeatherCanvasEngine.prototype.getFxCanvas = function () {
        return this.fxCanvas;
    };

    WeatherCanvasEngine.prototype.getCurrentPalette = function () {
        return this.currentPalette;
    };

    WeatherCanvasEngine.prototype.setLightTheme = function (isLight) {
        this.isLightUi = !!isLight;
    };

    WeatherCanvasEngine.prototype.setHeroBottom = function (y) {
        this.heroBottomY = (typeof y === 'number') ? y : 470;
    };

    WeatherCanvasEngine.prototype.isHighMotionScene = function () {
        var sk = this.sceneKey;
        return sk === 'rain-light' || sk === 'rain-heavy' || sk === 'thunderstorm' || sk === 'snow';
    };

    WeatherCanvasEngine.prototype.needsCardRects = function () {
        return this.isHighMotionScene();
    };

    WeatherCanvasEngine.prototype.needsOverlay = function (sk) {
        var key = sk || this.sceneKey;
        return key === 'clear-day' || key === 'fog' || key === 'rain-light' ||
            key === 'rain-heavy' || key === 'thunderstorm' || key === 'snow' ||
            this.splashes.length > 0 || this.lightningFlash > 0.01;
    };

    WeatherCanvasEngine.prototype.releaseBuffers = function () {
        this.fxCanvas.width = 1;
        this.fxCanvas.height = 1;
        if (this.overlayCanvas && this.overlayCanvas !== this.fxCanvas) {
            this.overlayCanvas.width = 1;
            this.overlayCanvas.height = 1;
        }
        this._cachedSkyGrad = null;
        this._skyGradDirty = true;
        this._overlayWasDrawn = false;
    };

    WeatherCanvasEngine.prototype.resize = function () {
        var rawDpr = window.devicePixelRatio || 1;
        var separateOverlay = this.overlayCanvas && this.overlayCanvas !== this.fxCanvas;
        this.bgDpr = clamp(rawDpr, 1, 1.5);
        this.overlayDpr = separateOverlay ? clamp(rawDpr, 1, 2.0) : this.bgDpr;
        this.width = window.innerWidth || 400;
        this.height = window.innerHeight || 640;

        var bgW = Math.round(this.width * this.bgDpr);
        var bgH = Math.round(this.height * this.bgDpr);

        if (this.fxCanvas.width !== bgW || this.fxCanvas.height !== bgH) {
            this.fxCanvas.width = bgW;
            this.fxCanvas.height = bgH;
        }
        if (this.fxCanvas !== this.overlayCanvas) {
            this.fxCanvas.style.width = '100%';
            this.fxCanvas.style.height = '100%';
        }
        if (separateOverlay) {
            var ovW = Math.round(this.width * this.overlayDpr);
            var ovH = Math.round(this.height * this.overlayDpr);
            if (this.overlayCanvas.width !== ovW || this.overlayCanvas.height !== ovH) {
                this.overlayCanvas.width = ovW;
                this.overlayCanvas.height = ovH;
            }
            this.overlayCanvas.style.width = '100%';
            this.overlayCanvas.style.height = '100%';
        }
        this._skyGradDirty = true;
        this._overlayWasDrawn = true;
    };

    WeatherCanvasEngine.prototype.setScene = function (sceneKey, localHour) {
        var nextKey = sceneKey || 'clear-day';
        var nextHour = (typeof localHour === 'number') ? localHour : 12;
        if (nextKey === this.sceneKey && nextHour === this.localHour) {
            return;
        }
        this.sceneKey = nextKey;
        this.localHour = nextHour;
        this.fromPalette = [
            this.currentPalette[0].slice(),
            this.currentPalette[1].slice(),
            this.currentPalette[2].slice()
        ];
        this.targetPalette = getSkyPalette(nextKey, nextHour);
        this.paletteT = 0;
        this._skyGradDirty = true;
        this.lightningFlash = 0;
        this.lightningCloudGlow = 0;
        this.lightningBolt = null;
        this.splashes = [];
        this._ensureRainSnowCounts();
    };

    WeatherCanvasEngine.prototype.updateCardRects = function (rects) {
        this.cardRects = Array.isArray(rects) ? rects : [];
    };

    WeatherCanvasEngine.prototype._initParticles = function () {
        var i;
        this.stars = [];
        for (i = 0; i < 95; i++) {
            this.stars.push({
                x: Math.random(),
                y: Math.random() * 0.78,
                r: Math.random() < 0.16 ? (1.4 + Math.random() * 1.1) : (0.55 + Math.random() * 0.9),
                phase: Math.random() * Math.PI * 2,
                speed: 1.2 + Math.random() * 2.4,
                warm: Math.random() < 0.25
            });
        }

        this.clouds = [];
        for (i = 0; i < 9; i++) {
            var depth = i < 3 ? 0 : (i < 6 ? 1 : 2);
            this.clouds.push({
                x: Math.random() * 1.5 - 0.25,
                y: 0.02 + depth * 0.09 + Math.random() * 0.18,
                scale: 0.65 + depth * 0.24 + Math.random() * 0.35,
                speed: (0.008 + depth * 0.008) * (0.75 + Math.random() * 0.55),
                depth: depth,
                alpha: 0.45 + Math.random() * 0.45
            });
        }

        this.motes = [];
        for (i = 0; i < 22; i++) {
            this.motes.push({
                x: Math.random(),
                y: Math.random(),
                r: 1.0 + Math.random() * 2.4,
                vx: (Math.random() - 0.4) * 0.012,
                vy: -0.006 - Math.random() * 0.012,
                phase: Math.random() * Math.PI * 2,
                alpha: 0.14 + Math.random() * 0.28
            });
        }

        this.fogBands = [];
        for (i = 0; i < 5; i++) {
            this.fogBands.push({
                x: Math.random() * 1.2 - 0.1,
                y: 0.08 + i * 0.19,
                h: 0.24 + Math.random() * 0.16,
                speed: (i % 2 === 0 ? 1 : -1) * (0.012 + Math.random() * 0.012),
                alpha: 0.16 + Math.random() * 0.14
            });
        }

        this.raindrops = [];
        this.snowflakes = [];
        this._ensureRainSnowCounts();
    };

    WeatherCanvasEngine.prototype._ensureRainSnowCounts = function () {
        var desiredRain = 0;
        if (this.sceneKey === 'rain-light') desiredRain = 65;
        else if (this.sceneKey === 'rain-heavy') desiredRain = 135;
        else if (this.sceneKey === 'thunderstorm') desiredRain = 165;

        while (this.raindrops.length < desiredRain) {
            var layer = Math.random() < 0.45 ? 0 : (Math.random() < 0.7 ? 1 : 2);
            this.raindrops.push({
                x: Math.random() * (this.width + 120) - 60,
                y: Math.random() * (this.height + 100) - 100,
                len: 10 + layer * 8 + Math.random() * 8,
                speed: 420 + layer * 210 + Math.random() * 120,
                layer: layer,
                alpha: 0.18 + layer * 0.18
            });
        }
        if (this.raindrops.length > desiredRain) {
            this.raindrops.length = desiredRain;
        }

        var desiredSnow = this.sceneKey === 'snow' ? 92 : 0;
        while (this.snowflakes.length < desiredSnow) {
            var sLayer = Math.random() < 0.42 ? 0 : (Math.random() < 0.75 ? 1 : 2);
            this.snowflakes.push({
                x: Math.random() * this.width,
                y: Math.random() * this.height,
                r: 1.2 + sLayer * 1.4 + Math.random() * 1.3,
                vy: 22 + sLayer * 22 + Math.random() * 16,
                swayAmp: 12 + sLayer * 10 + Math.random() * 8,
                swayFreq: 0.7 + Math.random() * 1.1,
                phase: Math.random() * Math.PI * 2,
                alpha: 0.35 + sLayer * 0.22 + Math.random() * 0.14
            });
        }
        if (this.snowflakes.length > desiredSnow) {
            this.snowflakes.length = desiredSnow;
        }
    };

    WeatherCanvasEngine.prototype.step = function (dt) {
        if (dt > 0.05) dt = 0.05;
        if (dt < 0) dt = 0;
        this.time += dt;
        this._update(dt);
        this._renderFx();
        this._renderOverlay();
    };

    WeatherCanvasEngine.prototype._update = function (dt) {
        this._paletteChangedThisFrame = false;
        if (this.paletteT < 1.0) {
            this.paletteT = Math.min(1.0, this.paletteT + dt / 0.7);
            var ease = 1 - Math.pow(1 - this.paletteT, 3);
            this.currentPalette = [
                lerpRgb(this.fromPalette[0], this.targetPalette[0], ease),
                lerpRgb(this.fromPalette[1], this.targetPalette[1], ease),
                lerpRgb(this.fromPalette[2], this.targetPalette[2], ease)
            ];
            this._paletteChangedThisFrame = true;
        }

        var i;
        var sk = this.sceneKey;

        if (sk === 'partly-cloudy-day' || sk === 'partly-cloudy-night' ||
            sk === 'cloudy' || sk === 'rain-light' || sk === 'rain-heavy' || sk === 'thunderstorm') {
            var speedMult = (sk === 'thunderstorm' ? 1.9 : (sk === 'rain-heavy' ? 1.45 : 1.0));
            for (i = 0; i < this.clouds.length; i++) {
                var c = this.clouds[i];
                c.x += c.speed * speedMult * dt;
                if (c.x > 1.38) {
                    c.x = -0.58;
                    c.y = 0.01 + c.depth * 0.09 + Math.random() * 0.16;
                }
            }
        }

        if (sk === 'clear-day') {
            for (i = 0; i < this.motes.length; i++) {
                var m = this.motes[i];
                m.x += m.vx * dt;
                m.y += m.vy * dt;
                if (m.y < -0.05) { m.y = 1.05; m.x = Math.random(); }
                if (m.x < -0.05) m.x = 1.05;
                if (m.x > 1.05) m.x = -0.05;
            }
        }

        if (sk === 'clear-night') {
            if (this.shootingStar) {
                var ss = this.shootingStar;
                ss.age += dt;
                ss.x += ss.vx * dt;
                ss.y += ss.vy * dt;
                if (ss.age >= ss.life) {
                    this.shootingStar = null;
                    this.shootingTimer = 4.2 + Math.random() * 3.8;
                }
            } else {
                this.shootingTimer -= dt;
                if (this.shootingTimer <= 0) {
                    this.shootingStar = {
                        x: this.width * (0.2 + Math.random() * 0.65),
                        y: this.height * (0.06 + Math.random() * 0.24),
                        vx: -(240 + Math.random() * 140),
                        vy: 120 + Math.random() * 90,
                        age: 0,
                        life: 0.72 + Math.random() * 0.35
                    };
                }
            }
        } else {
            this.shootingStar = null;
        }

        if (sk === 'fog') {
            for (i = 0; i < this.fogBands.length; i++) {
                var fb = this.fogBands[i];
                fb.x += fb.speed * dt;
                if (fb.x > 0.45) fb.x = -0.45;
                if (fb.x < -0.45) fb.x = 0.45;
            }
        }

        if (this.raindrops.length > 0) {
            var windSlope = (sk === 'thunderstorm' ? -0.22 : (sk === 'rain-heavy' ? -0.14 : -0.08));
            for (i = 0; i < this.raindrops.length; i++) {
                var d = this.raindrops[i];
                var prevY = d.y;
                d.x += d.speed * windSlope * dt;
                d.y += d.speed * dt;

                if (d.layer >= 1 && this.cardRects.length > 0 && Math.random() < (sk === 'rain-light' ? 0.55 : 0.72)) {
                    for (var rIdx = 0; rIdx < this.cardRects.length; rIdx++) {
                        var rect = this.cardRects[rIdx];
                        if (prevY <= rect.top && d.y >= rect.top &&
                            d.x >= rect.left + 12 && d.x <= rect.right - 12) {
                            if (this.splashes.length < 48) {
                                this._spawnSplash(d.x, rect.top);
                            }
                            d.y = -20 - Math.random() * 80;
                            d.x = Math.random() * (this.width + 120) - 40;
                            break;
                        }
                    }
                }

                if (d.y > this.height + 30 || d.x < -80) {
                    d.y = -20 - Math.random() * 140;
                    d.x = Math.random() * (this.width + 160) - 20;
                }
            }
        }

        for (i = this.splashes.length - 1; i >= 0; i--) {
            var sp = this.splashes[i];
            sp.age += dt;
            if (sp.age >= sp.life) {
                this.splashes.splice(i, 1);
                continue;
            }
            if (sp.kind === 'drop') {
                sp.x += sp.vx * dt;
                sp.y += sp.vy * dt;
                sp.vy += 260 * dt;
            }
        }

        if (this.snowflakes.length > 0) {
            for (i = 0; i < this.snowflakes.length; i++) {
                var sf = this.snowflakes[i];
                sf.y += sf.vy * dt;
                sf.x += Math.sin(this.time * sf.swayFreq + sf.phase) * sf.swayAmp * dt;
                if (sf.y > this.height + 12) {
                    sf.y = -12;
                    sf.x = Math.random() * this.width;
                }
                if (sf.x < -12) sf.x = this.width + 12;
                if (sf.x > this.width + 12) sf.x = -12;
            }
        }

        if (sk === 'thunderstorm') {
            this.lightningFlash = Math.max(0, this.lightningFlash - dt * 3.8);
            this.lightningCloudGlow = Math.max(0, this.lightningCloudGlow - dt * 2.4);
            if (this.lightningBoltLife > 0) {
                this.lightningBoltLife -= dt;
                if (this.lightningBoltLife <= 0) {
                    this.lightningBolt = null;
                }
            }
            this.lightningTimer -= dt;
            if (this.lightningTimer <= 0) {
                this._triggerLightning();
                this.lightningTimer = 3.2 + Math.random() * 4.5;
            }
            for (i = this.lightningFlickerQueue.length - 1; i >= 0; i--) {
                var fq = this.lightningFlickerQueue[i];
                fq.delay -= dt;
                if (fq.delay <= 0) {
                    this.lightningFlash = Math.max(this.lightningFlash, fq.intensity);
                    this.lightningCloudGlow = Math.max(this.lightningCloudGlow, fq.cloud);
                    if (fq.showBolt) {
                        this.lightningBolt = this._buildBolt();
                        this.lightningBoltLife = 0.20;
                    }
                    this.lightningFlickerQueue.splice(i, 1);
                }
            }
        } else {
            this.lightningFlash = 0;
            this.lightningCloudGlow = 0;
            this.lightningBolt = null;
            this.lightningFlickerQueue = [];
        }
    };

    WeatherCanvasEngine.prototype._spawnSplash = function (x, y) {
        this.splashes.push({
            kind: 'ripple',
            x: x,
            y: y,
            age: 0,
            life: 0.34,
            maxR: 6 + Math.random() * 6
        });
        var count = 2 + (Math.random() < 0.4 ? 1 : 0);
        for (var i = 0; i < count; i++) {
            this.splashes.push({
                kind: 'drop',
                x: x,
                y: y,
                vx: (Math.random() - 0.5) * 68,
                vy: -(48 + Math.random() * 58),
                age: 0,
                life: 0.32 + Math.random() * 0.14
            });
        }
    };

    WeatherCanvasEngine.prototype._triggerLightning = function () {
        this.lightningCloudGlow = 0.85;
        this.lightningFlash = 0.32;
        if (Math.random() < 0.72) {
            this.lightningBolt = this._buildBolt();
            this.lightningBoltLife = 0.22;
        }
        if (Math.random() < 0.65) {
            this.lightningFlickerQueue.push({
                delay: 0.11 + Math.random() * 0.08,
                intensity: 0.24,
                cloud: 0.68,
                showBolt: true
            });
        }
    };

    WeatherCanvasEngine.prototype._buildBolt = function () {
        var startX = this.width * (0.20 + Math.random() * 0.60);
        var startY = this.height * 0.04;
        var endY = this.height * (0.34 + Math.random() * 0.22);
        var segs = 10;
        var pts = [{ x: startX, y: startY }];
        var x = startX;
        var y = startY;
        var branches = [];

        for (var i = 1; i <= segs; i++) {
            x += (Math.random() - 0.5) * 44;
            y = lerp(startY, endY, i / segs);
            pts.push({ x: x, y: y });

            if (i >= 2 && i <= segs - 2 && Math.random() < 0.42) {
                var bPts = [{ x: x, y: y }];
                var bx = x;
                var by = y;
                var dir = Math.random() < 0.5 ? -1 : 1;
                for (var b = 0; b < 3; b++) {
                    bx += dir * (10 + Math.random() * 20);
                    by += 16 + Math.random() * 18;
                    bPts.push({ x: bx, y: by });
                }
                branches.push(bPts);
            }
        }
        return { main: pts, branches: branches };
    };

    WeatherCanvasEngine.prototype._renderFx = function () {
        var ctx = this.ctx;
        var w = this.width;
        var h = this.height;
        var sk = this.sceneKey;

        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.clearRect(0, 0, this.fxCanvas.width, this.fxCanvas.height);
        ctx.scale(this.bgDpr, this.bgDpr);

        if (this.drawSky) {
            if (this._skyGradDirty || !this._cachedSkyGrad || this._paletteChangedThisFrame) {
                var grad = ctx.createLinearGradient(0, 0, 0, h);
                grad.addColorStop(0, rgbCss(this.currentPalette[0]));
                grad.addColorStop(0.52, rgbCss(this.currentPalette[1]));
                grad.addColorStop(1, rgbCss(this.currentPalette[2]));
                this._cachedSkyGrad = grad;
                this._skyGradDirty = false;
            }
            ctx.fillStyle = this._cachedSkyGrad;
            ctx.fillRect(0, 0, w, h);
        }

        if (sk === 'clear-night' || sk === 'partly-cloudy-night') {
            this._drawStars(ctx, w, h, sk === 'clear-night' ? 1.0 : 0.55);
            this._drawMoon(ctx, w, h, sk === 'clear-night' ? 1.0 : 0.72);
            if (this.shootingStar) {
                this._drawShootingStar(ctx);
            }
        }

        if (sk === 'clear-day' || sk === 'partly-cloudy-day') {
            this._drawSunAndRays(ctx, w, h, sk === 'clear-day' ? 1.0 : 0.58);
        }

        if (sk === 'fog') {
            var fg = ctx.createRadialGradient(w * 0.78, h * 0.14, 10, w * 0.78, h * 0.14, w * 0.65);
            fg.addColorStop(0, 'rgba(244, 248, 252, 0.30)');
            fg.addColorStop(1, 'rgba(244, 248, 252, 0)');
            ctx.fillStyle = fg;
            ctx.fillRect(0, 0, w, h);
        }

        if (sk === 'partly-cloudy-day' || sk === 'partly-cloudy-night' ||
            sk === 'cloudy' || sk === 'rain-light' || sk === 'rain-heavy' || sk === 'thunderstorm') {
            this._drawClouds(ctx, w, h, sk);
        }

        if (sk === 'thunderstorm') {
            if (this.lightningCloudGlow > 0.01) {
                var lg = ctx.createRadialGradient(w * 0.45, h * 0.12, 12, w * 0.45, h * 0.16, w * 0.85);
                lg.addColorStop(0, 'rgba(182, 204, 255,' + (this.lightningCloudGlow * 0.55).toFixed(3) + ')');
                lg.addColorStop(1, 'rgba(120, 150, 255, 0)');
                ctx.fillStyle = lg;
                ctx.fillRect(0, 0, w, h);
            }
            if (this.lightningBolt) {
                this._drawLightningBolt(ctx);
            }
        }

        var separateOverlay = this.overlayCanvas && this.overlayCanvas !== this.fxCanvas;

        if (!separateOverlay) {
            if (sk === 'clear-day') {
                this._drawMotes(ctx, w, h, false);
            }
            if (sk === 'fog') {
                this._drawFog(ctx, w, h, 1.0);
            }
            if (this.raindrops.length > 0) {
                this._drawRain(ctx, sk, false);
            }
            if (this.snowflakes.length > 0) {
                this._drawSnow(ctx, false);
            }
            if (this.lightningFlash > 0.01) {
                ctx.fillStyle = 'rgba(220, 232, 255,' + (this.lightningFlash * 0.35).toFixed(3) + ')';
                ctx.fillRect(0, 0, w, h);
            }
        } else if (sk === 'fog') {
            this._drawFog(ctx, w, h, 0.72);
        }

        ctx.restore();
    };

    WeatherCanvasEngine.prototype._renderOverlay = function () {
        if (!this.overlayCtx) return;
        var ctx = this.overlayCtx;
        var separateOverlay = this.overlayCanvas !== this.fxCanvas;
        var sk = this.sceneKey;
        var w = this.width;
        var h = this.height;

        if (separateOverlay && !this.needsOverlay(sk)) {
            if (this._overlayWasDrawn) {
                ctx.save();
                ctx.setTransform(1, 0, 0, 1, 0, 0);
                ctx.clearRect(0, 0, this.overlayCanvas.width, this.overlayCanvas.height);
                ctx.restore();
                this._overlayWasDrawn = false;
            }
            return;
        }

        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        if (!this.drawSky || separateOverlay) {
            ctx.clearRect(0, 0, this.overlayCanvas.width, this.overlayCanvas.height);
        }
        ctx.scale(this.overlayDpr, this.overlayDpr);

        if (separateOverlay) {
            if (sk === 'clear-day') {
                this._drawMotes(ctx, w, h, this.isLightUi);
            }
            if (sk === 'fog') {
                this._drawFog(ctx, w, h, this.isLightUi ? 0.36 : 0.48);
            }
            if (this.raindrops.length > 0) {
                this._drawRain(ctx, sk, this.isLightUi);
            }
            if (this.snowflakes.length > 0) {
                this._drawSnow(ctx, this.isLightUi);
            }
            if (this.lightningFlash > 0.01) {
                ctx.fillStyle = 'rgba(218, 234, 255,' + (this.lightningFlash * (this.isLightUi ? 0.24 : 0.32)).toFixed(3) + ')';
                ctx.fillRect(0, 0, w, h);
            }
        }

        if (this.splashes.length > 0) {
            this._drawSplashes(ctx, this.isLightUi);
        }
        if (this.snowflakes.length > 0) {
            this._drawFrostRim(ctx, this.isLightUi);
        }

        ctx.restore();
        this._overlayWasDrawn = true;
    };

    WeatherCanvasEngine.prototype._drawSunAndRays = function (ctx, w, h, intensity) {
        var sx = w * 0.82;
        var sy = Math.min(h * 0.21, 134);
        var isGolden = (this.localHour >= 5 && this.localHour < 8) || (this.localHour >= 17 && this.localHour < 20);
        var sprites = isGolden ? this.sunSpritesGolden : this.sunSpritesNormal;

        ctx.save();
        ctx.globalCompositeOperation = 'lighter';
        ctx.globalAlpha = intensity;

        var outerR = w * 0.90;
        ctx.drawImage(sprites.outerGlow, sx - outerR, sy - outerR, outerR * 2, outerR * 2);

        ctx.save();
        ctx.translate(sx, sy);
        ctx.rotate(this.time * 0.035);
        var rayR = w * 1.1;
        ctx.drawImage(sprites.rays, -rayR, -rayR, rayR * 2, rayR * 2);
        ctx.restore();

        var flareStops = [
            { t: 0.28, r: 22, a: 0.07 },
            { t: 0.44, r: 10, a: 0.10 },
            { t: 0.62, r: 34, a: 0.045 },
            { t: 0.82, r: 15, a: 0.06 }
        ];
        for (var f = 0; f < flareStops.length; f++) {
            var fs = flareStops[f];
            var fx = lerp(sx, w * 0.12, fs.t) + Math.sin(this.time * 0.35 + f) * 4;
            var fy = lerp(sy, h * 0.68, fs.t);
            ctx.fillStyle = 'rgba(' + sprites.coreColor + ',' + fs.a.toFixed(3) + ')';
            ctx.beginPath();
            ctx.arc(fx, fy, fs.r, 0, Math.PI * 2);
            ctx.fill();
        }

        ctx.drawImage(sprites.disc, sx - 32, sy - 32, 64, 64);

        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawMotes = function (ctx, w, h, lightUi) {
        ctx.save();
        for (var i = 0; i < this.motes.length; i++) {
            var m = this.motes[i];
            var pulse = 0.65 + 0.35 * Math.sin(this.time * 1.4 + m.phase);
            var a = m.alpha * pulse * (lightUi ? 1.05 : 1.0);
            ctx.fillStyle = lightUi
                ? ('rgba(255,212,110,' + clamp(a, 0, 0.55).toFixed(3) + ')')
                : ('rgba(255,250,232,' + a.toFixed(3) + ')');
            ctx.beginPath();
            ctx.arc(m.x * w, m.y * h, m.r, 0, Math.PI * 2);
            ctx.fill();
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawStars = function (ctx, w, h, alphaMult) {
        var buckets = this._starBuckets;
        var b;
        for (b = 0; b < 8; b++) {
            buckets[b].length = 0;
        }
        for (var i = 0; i < this.stars.length; i++) {
            var s = this.stars[i];
            var tw = 0.35 + 0.65 * (0.5 + 0.5 * Math.sin(this.time * s.speed + s.phase));
            var ab = Math.floor(((tw - 0.35) / 0.65) * 4);
            if (ab < 0) ab = 0;
            if (ab > 3) ab = 3;
            buckets[(s.warm ? 4 : 0) + ab].push(s);
        }

        ctx.save();
        var twoPi = Math.PI * 2;
        for (b = 0; b < 8; b++) {
            var arr = buckets[b];
            if (!arr.length) continue;
            var warm = b >= 4;
            var aIdx = b & 3;
            var a = (0.43 + aIdx * 0.165) * alphaMult;
            ctx.fillStyle = warm
                ? 'rgba(255,244,218,' + a.toFixed(3) + ')'
                : 'rgba(220,236,255,' + a.toFixed(3) + ')';
            ctx.beginPath();
            for (var j = 0; j < arr.length; j++) {
                var st = arr[j];
                var sx = st.x * w;
                var sy = st.y * h;
                ctx.moveTo(sx + st.r, sy);
                ctx.arc(sx, sy, st.r, 0, twoPi);
            }
            ctx.fill();
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawMoon = function (ctx, w, h, alphaMult) {
        var mx = w * 0.79;
        var my = Math.min(h * 0.22, 140);
        ctx.save();
        ctx.globalAlpha = alphaMult;
        ctx.drawImage(this.moonGlowSprite, mx - 145, my - 145, 290, 290);
        var drawSize = 96;
        ctx.drawImage(this.moonSprite, mx - drawSize * 0.5, my - drawSize * 0.5, drawSize, drawSize);
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawShootingStar = function (ctx) {
        var ss = this.shootingStar;
        var p = ss.age / ss.life;
        var fade = Math.sin(p * Math.PI);
        var tailX = ss.x - ss.vx * 0.24;
        var tailY = ss.y - ss.vy * 0.24;
        var g = ctx.createLinearGradient(ss.x, ss.y, tailX, tailY);
        g.addColorStop(0, 'rgba(255,255,255,' + (0.92 * fade).toFixed(3) + ')');
        g.addColorStop(1, 'rgba(180,210,255,0)');
        ctx.save();
        ctx.strokeStyle = g;
        ctx.lineWidth = 2;
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(ss.x, ss.y);
        ctx.lineTo(tailX, tailY);
        ctx.stroke();
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawClouds = function (ctx, w, h, sk) {
        var sprite;
        var maxCount = this.clouds.length;
        var alphaScale = 1.0;

        if (sk === 'partly-cloudy-day') {
            sprite = this.cloudLight;
            maxCount = 5;
            alphaScale = 0.85;
        } else if (sk === 'partly-cloudy-night') {
            sprite = this.cloudDark;
            maxCount = 5;
            alphaScale = 0.65;
        } else if (sk === 'cloudy') {
            sprite = this.cloudSoft;
            maxCount = 9;
            alphaScale = 0.95;
        } else if (sk === 'rain-light') {
            sprite = this.cloudDark;
            maxCount = 8;
            alphaScale = 0.82;
        } else if (sk === 'rain-heavy') {
            sprite = this.cloudDark;
            maxCount = 9;
            alphaScale = 1.0;
        } else {
            sprite = this.cloudStorm;
            maxCount = 9;
            alphaScale = 1.0;
        }

        ctx.save();
        for (var i = 0; i < maxCount; i++) {
            var c = this.clouds[i];
            var cw = sprite.width * c.scale * (w / 400);
            var ch = sprite.height * c.scale * (w / 400);
            ctx.globalAlpha = clamp(c.alpha * alphaScale, 0, 1);
            ctx.drawImage(sprite, c.x * w - cw * 0.2, c.y * h - ch * 0.2, cw, ch);
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawFog = function (ctx, w, h, alphaMult) {
        var am = (typeof alphaMult === 'number') ? alphaMult : 1.0;
        ctx.save();
        for (var i = 0; i < this.fogBands.length; i++) {
            var fb = this.fogBands[i];
            var cy = fb.y * h;
            var bh = fb.h * h;
            ctx.globalAlpha = clamp(fb.alpha * am, 0, 1);
            ctx.drawImage(this.fogSprite, fb.x * w - w * 0.3, cy - bh * 0.5, w * 1.6, bh);
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawRain = function (ctx, sk, lightUi) {
        var slope = (sk === 'thunderstorm' ? -0.22 : (sk === 'rain-heavy' ? -0.14 : -0.08));
        var buckets = this._rainBuckets;
        var b;
        for (b = 0; b < 6; b++) {
            buckets[b].length = 0;
        }
        for (var i = 0; i < this.raindrops.length; i++) {
            var d = this.raindrops[i];
            var zone = (lightUi && d.y >= this.heroBottomY) ? 1 : 0;
            buckets[zone * 3 + d.layer].push(d);
        }

        ctx.save();
        ctx.lineCap = 'round';
        var layerWidths = [0.8, 1.15, 1.55];
        var layerAlphas = [0.18, 0.36, 0.54];
        for (b = 0; b < 6; b++) {
            var arr = buckets[b];
            if (!arr.length) continue;
            var isLightCard = b >= 3;
            var layer = b % 3;
            var alpha = layerAlphas[layer];
            ctx.strokeStyle = isLightCard
                ? ('rgba(20, 118, 204,' + (alpha * 0.92).toFixed(3) + ')')
                : ('rgba(218, 236, 255,' + alpha.toFixed(3) + ')');
            ctx.lineWidth = layerWidths[layer];
            ctx.beginPath();
            for (var j = 0; j < arr.length; j++) {
                var rd = arr[j];
                ctx.moveTo(rd.x, rd.y);
                ctx.lineTo(rd.x + rd.len * slope, rd.y + rd.len);
            }
            ctx.stroke();
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawSplashes = function (ctx, lightUi) {
        ctx.save();
        for (var i = 0; i < this.splashes.length; i++) {
            var sp = this.splashes[i];
            var t = sp.age / sp.life;
            var alpha = (1 - t);
            if (sp.kind === 'ripple') {
                ctx.strokeStyle = lightUi
                    ? ('rgba(0, 120, 212,' + (alpha * 0.72).toFixed(3) + ')')
                    : ('rgba(235, 246, 255,' + (alpha * 0.65).toFixed(3) + ')');
                ctx.lineWidth = 1.25;
                ctx.beginPath();
                ctx.ellipse(sp.x, sp.y + 1, sp.maxR * t, Math.max(1, 2.3 * t), 0, 0, Math.PI * 2);
                ctx.stroke();
            } else {
                ctx.fillStyle = lightUi
                    ? ('rgba(0, 120, 212,' + (alpha * 0.88).toFixed(3) + ')')
                    : ('rgba(240, 248, 255,' + (alpha * 0.88).toFixed(3) + ')');
                ctx.beginPath();
                ctx.arc(sp.x, sp.y, 1.55 * (1 - t * 0.35), 0, Math.PI * 2);
                ctx.fill();
            }
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawSnow = function (ctx, lightUi) {
        ctx.save();
        for (var i = 0; i < this.snowflakes.length; i++) {
            var sf = this.snowflakes[i];
            var isBelowHero = lightUi && sf.y >= this.heroBottomY;
            var sprite = isBelowHero ? this.snowSpriteLightCard : this.snowSpriteWhite;
            var rad = sf.r * 1.6;
            ctx.globalAlpha = clamp(isBelowHero ? sf.alpha * 1.05 : sf.alpha, 0, 1);
            ctx.drawImage(sprite, sf.x - rad, sf.y - rad, rad * 2, rad * 2);
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawFrostRim = function (ctx, lightUi) {
        if (!this.cardRects.length) return;
        ctx.save();
        for (var i = 0; i < this.cardRects.length; i++) {
            var r = this.cardRects[i];
            if (r.top < 46 || r.top > this.height - 20) continue;
            var g = ctx.createLinearGradient(r.left + 12, r.top, r.right - 12, r.top);
            if (lightUi) {
                g.addColorStop(0, 'rgba(110,182,244,0)');
                g.addColorStop(0.18, 'rgba(110,182,244,0.65)');
                g.addColorStop(0.5, 'rgba(255,255,255,0.92)');
                g.addColorStop(0.82, 'rgba(110,182,244,0.65)');
                g.addColorStop(1, 'rgba(110,182,244,0)');
            } else {
                g.addColorStop(0, 'rgba(255,255,255,0)');
                g.addColorStop(0.2, 'rgba(220,242,255,0.52)');
                g.addColorStop(0.5, 'rgba(255,255,255,0.78)');
                g.addColorStop(0.8, 'rgba(220,242,255,0.52)');
                g.addColorStop(1, 'rgba(255,255,255,0)');
            }
            ctx.fillStyle = g;
            ctx.fillRect(r.left + 12, r.top - 1, Math.max(0, r.right - r.left - 24), 2.5);
        }
        ctx.restore();
    };

    WeatherCanvasEngine.prototype._drawLightningBolt = function (ctx) {
        var bolt = this.lightningBolt;
        if (!bolt) return;
        var alpha = clamp(this.lightningBoltLife / 0.16, 0, 1);

        ctx.save();
        ctx.lineCap = 'round';
        ctx.lineJoin = 'round';

        function strokePath(pts, color, width) {
            ctx.strokeStyle = color;
            ctx.lineWidth = width;
            ctx.beginPath();
            ctx.moveTo(pts[0].x, pts[0].y);
            for (var i = 1; i < pts.length; i++) {
                ctx.lineTo(pts[i].x, pts[i].y);
            }
            ctx.stroke();
        }

        strokePath(bolt.main, 'rgba(130, 182, 255,' + (0.45 * alpha).toFixed(3) + ')', 10);
        strokePath(bolt.main, 'rgba(200, 224, 255,' + (0.72 * alpha).toFixed(3) + ')', 4.5);
        strokePath(bolt.main, 'rgba(255, 255, 255,' + (0.96 * alpha).toFixed(3) + ')', 1.8);

        for (var b = 0; b < bolt.branches.length; b++) {
            strokePath(bolt.branches[b], 'rgba(155, 200, 255,' + (0.35 * alpha).toFixed(3) + ')', 4.5);
            strokePath(bolt.branches[b], 'rgba(245, 250, 255,' + (0.82 * alpha).toFixed(3) + ')', 1.2);
        }

        ctx.restore();
    };

    global.WeatherCanvasEngine = WeatherCanvasEngine;
})(window);
