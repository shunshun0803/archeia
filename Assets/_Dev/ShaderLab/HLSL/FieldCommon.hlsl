// FieldCommon.hlsl
// -----------------------------------------------------------------------------
// フィールド（空 / 地面 / 草）のシェーダーで共通に使う関数集。
//
// 【なぜ共通化するか】
//  ・地面と草の色むら（ノイズ）を「同じ関数・同じワールド座標」で計算すると、草の根元の色が
//    その場所の地面の色とぴったり一致し、草が地面から生えているように自然になじむ。
//  ・トゥーンの階調（影の段差）の付け方を 1 か所で決めておけば、地面と草で影の硬さがそろう。
// -----------------------------------------------------------------------------
#ifndef TINKER_FIELD_COMMON_INCLUDED
#define TINKER_FIELD_COMMON_INCLUDED

// --- ノイズ -------------------------------------------------------------------

// 2D 座標 → 0..1 の擬似乱数（テクスチャを使わない定番のハッシュ）。
float FieldHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// バリューノイズ（格子点の乱数を滑らかに補間）。0..1。
// 補間に smoothstep 相当の 3t^2-2t^3 を使い、格子の継ぎ目が見えないようにする。
float FieldValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = FieldHash21(i);
    float b = FieldHash21(i + float2(1, 0));
    float c = FieldHash21(i + float2(0, 1));
    float d = FieldHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// fBm（周波数を倍・振幅を半分にしたノイズを重ねる）。大きなむらの中に細かいむらがある自然な模様になる。
// octaves はループ回数。3 程度で十分“絵画っぽい”むらになる。
float FieldFbm(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll(5)]
    for (int i = 0; i < octaves; i++)
    {
        sum += FieldValueNoise(p) * amp;
        p *= 2.02;   // ちょうど 2 倍だと模様の格子がそろって見えるので少しずらす
        amp *= 0.5;
    }
    return sum;
}

// --- 草地の色むら -------------------------------------------------------------

// ワールド座標(xz)から草地の色むら係数(0..1)を返す。地面シェーダーと草シェーダーの両方がこれを使う。
// scale が小さいほど大きなまだらになる（BotW のような、広い範囲でゆるく色が変わる草原）。
float FieldGrassPatch(float2 worldXZ, float scale)
{
    return saturate(FieldFbm(worldXZ * scale, 3) * 1.4 - 0.2);
}

// --- トゥーン階調 -------------------------------------------------------------

// 光の当たり具合(0..1)を、しきい値 threshold を境にした段差に変える。softness は段差のぼかし幅。
// 0.5 付近で急に明るさが変わる＝セル画のような 2 階調になる。
float FieldToonRamp(float lightAmount, float threshold, float softness)
{
    return smoothstep(threshold - softness, threshold + softness, lightAmount);
}

#endif // TINKER_FIELD_COMMON_INCLUDED
