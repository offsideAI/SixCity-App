struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 size : TEXCOORD1; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float4 uv : TEXCOORD2; half4 c : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

V Vert(A i)
{
    V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.ws = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
    o.uv = float4(i.uv, i.size); o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
    return o;
}

// What the glass sees: sky above, and a procedural street of facades below its skyline.
half3 StreetReflection(float3 ws, float3 r, half rough, float2 suv, float seed, half3 ambient, half open, Light sun)
{
    half3 sky = SixMirror(r, ws, rough, suv);
    float a = atan2(r.z, r.x) * 9.0 + dot(ws.xz, float2(0.021, 0.017));
    float col = floor(a);
    float top = (0.10 + 0.62 * Hash1(float2(col, 3.1))) * exp(-max(ws.y - 12, 0) / 70.0) + .55 * saturate(1 - open * 1.6);
    float edge = max(.02, fwidth(r.y)), below = 1 - smoothstep(top - edge, top + edge, r.y);
    float2 g = float2(frac(a) * 5, r.y * 46), gw = max(fwidth(float2(a * 5, g.y)), 1e-4);
    // Windows smaller than a pixel would sparkle, so they fade to their average.
    float win = lerp(.4875, step(.25, frac(g.x)) * step(.35, frac(g.y)), saturate(1.4 - 3 * max(gw.x, gw.y)));
    half3 wall = lerp(half3(.33, .315, .295), half3(.21, .23, .245), Hash1(float2(col, 9.7)));
    // Walls opposite are lit by the sun when they face it, more often higher up.
    half face = saturate(dot(normalize(r.xz + 1e-4), -normalize(sun.direction.xz + 1e-4)) * 1.4) * step(.35, Hash1(float2(col, 5.3))) * saturate((ws.y + r.y * 60 - 14) / 45);
    half3 city = (ambient * 1.3 + sun.color * .55 * face) * wall * lerp(1.1, .45, win) * (0.75 + 0.5 * Hash1(float2(col, 1.3)));
    if (_SixNight > .5) city += half3(1, .74, .44) * .9 * lerp(.3 * .4875, win * step(.6, Hash1(floor(g) + col * 7.3)), saturate(1.4 - 3 * max(gw.x, gw.y)));
    return lerp(sky, city, below);
}

half4 Frag(V i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // Phones keep "half" in 16 bits, too coarse to aim a ray: directions stay in float, or windows and reflections jitter.
    float3 N = normalize((float3)i.n);
    float3 T = normalize(float3(-N.z, 0, N.x)), B = float3(0, 1, 0);
    float3 view = GetWorldSpaceNormalizeViewDir(i.ws);
    float3 d = -float3(dot(view, T), dot(view, B), dot(view, N));   // ray in wall space, z < 0 goes in
    d.z = min(d.z, -0.04);
    // Never nearly zero, and always with its own sign: the wrong sign put a black line across the wall wherever the view ran level with it.
    d.xy = float2(d.x < 0 ? min(d.x, -1e-4) : max(d.x, 1e-4), d.y < 0 ? min(d.y, -1e-4) : max(d.y, 1e-4));
    float s = i.uv.x, v = i.uv.y, L = max(i.uv.z, .1), H = i.uv.w;
    float seed = round(i.c.r * 255), front = i.c.b, blank = i.c.a;
    float2 px = float2(fwidth(s), fwidth(v));

    // Window grid. Bays always divide the wall evenly.
    float base = front > .5 ? 4.75 : 0.0;
    bool shop = front > .5 && v < 4.15;
    float bay = shop ? 4.6 : _Bay, fh = shop ? 4.15 : _Floor;
    float bays = max(round(L / bay), 1); bay = L / bays;
    float floors = max(floor((H - base - .6) / fh), 1);
    if (!shop) fh = max((H - base - .6) / floors, 2.4);
    float2 cell = float2(floor(s / bay), shop ? -1 : floor((v - base) / fh));
    float2 q = float2(s - cell.x * bay, shop ? v : v - base - cell.y * fh);
    float winW = shop ? 1 - .5 / bay : _WinW, sill = shop ? .1 : _Sill, head = shop ? .06 : _Head;
    float depth = shop ? .28 : _Depth;
    float2 lo = float2(bay * (1 - winW) * .5, fh * sill), hi = float2(bay * (1 + winW) * .5, fh * (1 - head));
    float has = L > 1.6 && v > blank * H && v > 0 && (shop || (v > base && cell.y < floors)) ? 1 : 0;
    // Far away the grid is finer than a pixel, so it fades to its average.
    float detail = has * saturate(1.6 - 2.2 * max(px.x / bay, px.y / fh));

    float2 e = min(q - lo, hi - q);
    float2 aa = max(px, 1e-4);
    float inside = saturate(e.x / aa.x + .5) * saturate(e.y / aa.y + .5) * has;
    // March the recess: either the glass plane or one of the four reveals.
    float t = depth / -d.z;
    float2 g = q + d.xy * t;
    float2 toWall = (float2(d.x > 0 ? hi.x : lo.x, d.y > 0 ? hi.y : lo.y) - q) / d.xy;
    float side = min(toWall.x, toWall.y);
    bool reveal = inside > .5 && side < t;
    float3 revealN = toWall.x < toWall.y ? -sign(d.x) * T : -sign(d.y) * B;

    // Wall.
    float2 wuv = float2(s + seed * 1.37, v) / _WallScale;
    half3 tint = lerp(_TintA.rgb, _TintB.rgb, i.c.g);
    half3 alb = SAMPLE_TEXTURE2D(_Wall, sampler_Wall, wuv).rgb * tint;
    if (_Hue > 0)
    {
        // One plain paint colour for the whole house: cream, sand, pale blue, sage, rose, butter, grey or brick red.
        static const half3 paints[8] = { half3(1.06, .98, .8), half3(.95, .79, .58), half3(.57, .75, .94), half3(.67, .82, .6), half3(1.03, .68, .58), half3(1.1, .92, .5), half3(.64, .67, .7), half3(.7, .35, .27) };
        alb *= lerp(1, paints[(int)(seed * 7) % 8], _Hue);
    }
    if (_Boards > 0)
    {
        float row = v / .19, fade = saturate(1.4 - 2.4 * px.y / .19);
        alb *= 1 - _Boards * .3 * fade * smoothstep(.8, 1, 1 - frac(row));
    }
    half3 orm = SAMPLE_TEXTURE2D(_WallM, sampler_Wall, wuv).rgb;
    half3 nts = UnpackNormalScale(SAMPLE_TEXTURE2D(_WallN, sampler_Wall, wuv), 1);
    float stain = Fbm(float2(s * .55 + seed, v * .12)), macro = Fbm(float2(s, v) * .07 + seed);
    alb *= lerp(.78, 1.12, macro) * lerp(1, .82, stain * saturate(1 - v / 7)) * lerp(1, .86, saturate(stain * 1.6 - .5) * saturate(1 - (H - v) / 5));
    if (_Joints > 0)
    {
        float2 j = abs(frac(float2(s / (bay * .5), (v - base) / (fh * .5))) - .5) * float2(bay, fh) * .5;
        float2 w = (.25 * float2(bay, fh) - j);
        float line1 = 1 - saturate(min(w.x, w.y) / max(.012, max(px.x, px.y)));
        alb *= 1 - .55 * _Joints * line1 * saturate(1 - max(px.x, px.y) * 9);
    }
    half3 wn = normalize(T * nts.x + B * nts.y + N * nts.z);
    half ao = orm.r;
    if (reveal) { wn = revealN; ao *= .72; alb *= .9; }
    // Contact shading just outside and inside the opening.
    ao *= lerp(1, .8, inside * saturate(1 - min(e.x, e.y) * 5) * detail);

    // Glass, frames and spandrels.
    float2 paneSize = float2((hi.x - lo.x) / (shop ? 2 : max(_Panes, 1)), shop ? 3.0 : (hi.y - lo.y));
    float2 pq = g - lo; float2 pane = floor(pq / paneSize); float2 pf = pq - pane * paneSize;
    float2 pe = min(pf, paneSize - pf);
    float frame = 1 - saturate((min(pe.x, pe.y) - (shop ? .05 : _Mullion)) / max(px.x, px.y) + .5);
    float spandrel = shop ? 0 : step(g.y - lo.y, _Spandrel * fh);
    float3 rnd = Hash3(cell * 7.3 + seed * 3.1), prnd = Hash3(cell * 5.1 + pane * 17.7 + seed);

    // Interior mapping: a room one bay wide behind each window.
    float3 room = float3(bay, fh, shop ? 7 : 4.5 + 2 * rnd.z);
    float3 o3 = float3(g, 0);
    float3 inv = 1 / d;
    float3 k3 = (float3(d.x > 0 ? room.x : 0, d.y > 0 ? room.y : 0, -room.z) - o3) * inv;
    float k = max(min(k3.x, min(k3.y, k3.z)), 0);
    float3 hit = o3 + d * k;
    half3 inner = k >= k3.y ? (d.y > 0 ? half3(.82, .82, .8) : half3(.22, .19, .17)) : k == k3.z ? lerp(half3(.55, .52, .47), half3(.42, .46, .5), rnd.x) : half3(.5, .48, .45);
    float fall = exp(min(hit.z, 0) * .28);
    // Metres of room covered by one pixel: anything finer than that fades to its average instead of sparkling.
    float grain = max(px.x, px.y) * (1 + 1.5 * length(hit - o3) / max(length(i.ws - _WorldSpaceCameraPos), 1)) / max(-d.z, .1), crisp = saturate(1.5 - 7 * grain);
    // Two or three bays share a room's lamps, as offices do.
    float2 suite = float2(floor((cell.x + 40 * Hash1(float2(cell.y, seed))) / 3), cell.y);
    float3 srnd = Hash3(suite * 5.7 + seed * 1.9);
    float lampOn = shop ? 1 : step(1 - _Lit, srnd.y);
    float lamps = k == k3.y && d.y > 0 ? 3.5 * lerp(.29, step(.42, frac(hit.x * .55)) * step(.5, frac(hit.z * .5)), saturate(1.5 - 1.6 * grain)) : 0;
    if (k == k3.z) inner *= .55 + .45 * lerp(.5, step(.5, frac(hit.x * .8 + rnd.z)), saturate(1.5 - 2.4 * grain)) * step(hit.y, fh * .62);
    if (shop)
    {
        float3 h3 = Hash3(floor(float2(hit.x * 2.6, hit.y * 2.4)) + cell * 3.1 + seed);
        half3 brand = lerp(half3(.46, .4, .33), .25 + .4 * rnd, .22);
        if (k == k3.z) inner = lerp(brand, lerp(.34, lerp(dot(h3, .333), h3, .45) * .6 + .04, crisp), step(.3, hit.y) * step(hit.y, 2.4) * lerp(.72, step(.18, frac(hit.y * 2.4)) * step(.12, frac(hit.x * 2.6)), crisp));
        else if (k == k3.x) inner = brand * (.7 + .3 * lerp(.8, step(.2, frac(hit.z * 1.3)), crisp));
        // Low displays standing just behind the glass.
        float kd = (-1.1) * inv.z; float2 hd = g + d.xy * kd;
        if (kd > 0 && kd < k && hd.y < .55 + .55 * Hash1(float2(floor(hd.x * 1.4), seed + cell.x)) && frac(hd.x * 1.4) > .22) { inner = lerp(.2, Hash3(float2(floor(hd.x * 1.4), cell.x + seed)), .4) * .45 + .04; hit.z = -1.1; }
    }
    half open;
    half3 ambient = SixAmbient(i.ws, N, open);
    // At night far more rooms are lit, some buildings busier than others. Each room has its own white, from candle to office.
    float tiny = 1 - saturate(1.6 - 2.2 * max(px.x / bay, px.y / fh));
    float share1 = saturate((_Lit * 1.3 + .12) * lerp(.45, 1.5, frac(seed * .613)));
    half3 white = lerp(half3(1, .50, .19), half3(1, .74, .44), srnd.x * .7 + .5 * frac(seed * .291));
    if (_SixNight > .5) lampOn = shop ? 1 : max(step(1 - share1, srnd.y), step(1 - share1 * .5, rnd.y));
    half3 light = ambient * .30 * fall + (_SixNight > .5 ? lampOn * white * (shop ? .95 : .5 + .75 * srnd.z) * lerp(.45, 1, fall) * (1 + lamps * .7) : lampOn * half3(1, .9, .76) * (shop ? .4 : .16) * (1 + lamps));
    half3 interior = inner * light;
    // Blinds: some up, some at odd heights, in a few plain colours. A building mostly keeps to one.
    float drop = floor(frac(rnd.x * 7.7) * 5 + .4) / 5;
    float hasBlind = step(1 - _Blinds, lerp(srnd.z, rnd.z, .6));
    float up01 = saturate((g.y - lo.y) / (hi.y - lo.y));
    float blind = shop ? 0 : hasBlind * smoothstep(1 - drop - aa.y / fh, 1 - drop + aa.y / fh, up01);
    float tone = frac(seed * .173 + step(.8, rnd.y) * .4);
    half3 cloth = tone < .45 ? half3(.55, .555, .55) : tone < .8 ? half3(.33, .335, .34) : half3(.5, .475, .43);
    float slat = lerp(.84 + .16 * step(.3, frac(g.y * 14)), .952, saturate(aa.y * 34 - .3));
    interior = lerp(interior, cloth * slat * (ambient * .5 + .01 + (_SixNight > .5 && !shop ? lampOn * white * .8 : 0)), blind * .92);
    // Windows too small to draw one by one merge into lit and dark clusters, never finer than three pixels, that blend as they grow.
    // A far tower keeps its broken pattern of lights without sparkling.
    if (_SixNight > .5 && tiny > 0)
    {
        float grow = log2(max(max(px.x / bay, px.y / fh) * 3, 1)), whole = floor(grow), size = exp2(whole);
        float2 at = float2(s / bay, (v - base) / fh);
        float2 fine = Hash3(floor(at / size) * 3.7 + seed * 2.3 + whole * 11).xy, coarse = Hash3(floor(at / (size * 2)) * 3.7 + seed * 2.3 + whole * 11 + 11).xy;
        float lit = lerp(step(1 - share1, fine.x) * (.5 + fine.y), step(1 - share1, coarse.x) * (.5 + coarse.y), grow - whole);
        interior = lerp(interior, white * (shop ? .6 : .52 * lerp(share1, lit, .94)), tiny);
    }

    float3 gn = normalize(N + T * (prnd.x - .5) * .012 + B * (prnd.y - .5) * .01);
    float3 V3 = view;
    half fres = _Reflect + (1 - _Reflect) * pow(1 - saturate(dot(gn, V3)), 5);
    if (shop) fres = .06 + .94 * pow(1 - saturate(dot(gn, V3)), 5);
    float2 suv = GetNormalizedScreenSpaceUV(i.p);
    Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
    float3 mirror = reflect(-V3, gn); half3 refl;
    // Nearby glass shows the actual street; the made-up one stands in far away, where nobody can tell.
    float traced = saturate((420 - distance(i.ws, _WorldSpaceCameraPos)) / 90) * saturate(fres * 40) * step(.5, inside);
    [branch] if (traced > 0) refl = SixReflect(i.ws, N, mirror, SixGround(i.ws + N * 3), 0, suv); else refl = 0;
    [branch] if (traced < 1) refl = lerp(StreetReflection(i.ws, mirror, .03, suv, seed, ambient, open, sun), refl, traced);
    float3 hv = normalize((float3)sun.direction + V3);
    float spec = (_SixNight > .5 ? pow(saturate(dot(gn, hv)), 5000) * 20 : pow(saturate(dot(gn, hv)), 900) * 28) * sun.shadowAttenuation;
    // Towers differ: silver, near black, bronze or green glass.
    float gk = frac(seed * .377);
    half3 gv = gk < .35 ? half3(1.15, 1.12, 1.08) : gk < .6 ? half3(.55, .53, .5) : gk < .78 ? half3(1.25, 1.0, .72) : half3(.95, 1.1, 1.0);
    half3 glassTint = shop ? half3(.85, .9, .88) : _Glass.rgb * lerp(1, gv, _Vary);
    interior = lerp(interior, glassTint * ambient * .16, spandrel);
    half3 glass = interior * glassTint * (1 - fres) + refl * lerp(1, glassTint, .5) * fres + sun.color * spec * fres;

    // Compose. Frames and walls go through the standard lighting model.
    float glassMask = inside * detail * (reveal ? 0 : 1) * (1 - frame);
    float frameMask = inside * detail * (reveal ? 0 : 1) * frame;
    float solid = inside * detail * (reveal ? 0 : 1) * spandrel * _Span.a * (1 - frame);
    glassMask *= 1 - spandrel * _Span.a;
    alb = lerp(alb, _Span.rgb, solid);
    float share = (1 - _Spandrel * _Span.a) * has * saturate((hi.x - lo.x) / bay * (hi.y - lo.y) / fh);
    float blur = has * (1 - saturate(1.6 - 2.2 * max(px.x / bay, px.y / fh)));
    alb = lerp(alb, _Frame.rgb, frameMask);
    half smooth = lerp((1 - orm.g) * _WallSmooth, .55, saturate(frameMask + solid));
    InputData inp = SixInput(i.ws, i.p, lerp(wn, N, saturate(frameMask + solid)), i.fog);
    AmbientOcclusionFactor occ = GetScreenSpaceAmbientOcclusion(inp.normalizedScreenSpaceUV);
    half4 lit = UniversalFragmentPBR(inp, SixSurface(alb, 0, smooth, ao));
    half3 c = lerp(lit.rgb, glass, saturate(glassMask + share * blur));
    // Some towers light their crown.
    if (_SixNight > .5 && H > 70 && frac(seed * .717) < .45)
    {
        float hue = frac(seed * .371); half3 crown = hue < .5 ? half3(1, .8, .55) : hue < .75 ? half3(.85, .93, 1) : hue < .9 ? half3(1, .5, .2) : half3(.45, 1, .6);
        c += lerp(.35, 1, 1 - glassMask) * min(alb + .05, .4) * crown * 1.3 * smoothstep(9, 0, H - v);
    }
    c = SixFog(c, i.ws, i.fog);
    return half4(c, 1);
}
