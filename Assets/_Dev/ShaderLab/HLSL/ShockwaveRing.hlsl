// ShockwaveRing.hlsl
// -----------------------------------------------------------------------------
// 衝撃波リング（中空の輪）を "テクスチャなし" でプロシージャル生成する HLSL。
// VFX Graph の Output Particle Quad に割り当てた Shader Graph の
// 「Custom Function」ノードから呼び出して使う（生の .shader は VFX 出力に付けられないため）。
//
// 考え方:
//   クアッドの UV(0〜1) の中心 (0.5,0.5) からの距離 d を測り、
//   半径 radius の "線" の近く（|d - radius| が小さい所）だけ alpha を立てる。
//   これで中身の詰まった円盤ではなく、中が抜けたリング（輪郭線）になる。
//
//   d ---- 中心からの距離。中心=0、辺の中点=0.5、四隅=約0.707。
//   radius - リングの半径（0.0〜0.5 くらい。0.4 ならクアッド辺の少し内側に輪が出る）
//   thickness - 輪の太さ（線幅）。この幅の内側は全部不透明。
//   softness - 輪の内外のボケ幅。0 でシャープ、大きいほどふんわり。
//
// Shader Graph の Custom Function は関数名の末尾に精度サフィックスを要求するので
// "_float" 付きで定義する（ノードの Name には "ShockwaveRing" と入れる）。
// -----------------------------------------------------------------------------

#ifndef SHOCKWAVE_RING_INCLUDED
#define SHOCKWAVE_RING_INCLUDED

void ShockwaveRing_float(
    float2 uv,          // クアッドの UV（Shader Graph の UV ノードを繋ぐ）
    float  radius,      // リング半径（例: 0.4）
    float  thickness,   // 輪の太さ（例: 0.06）
    float  softness,    // 内外のボケ幅（例: 0.06）
    out float alpha)    // 出力: リング形状の alpha（0〜1）
{
    // 中心からの距離。UV を中心原点にずらして長さを取る。
    float d = length(uv - 0.5);

    // 輪の中心線（d == radius）からどれだけ離れているか。
    float edge = abs(d - radius);

    // thickness の半分までは芯（完全不透明）、そこから softness かけて 0 へ。
    // smoothstep は [a,b] の外/内で 0/1 に飽和するので、
    // 「離れるほど透明」にするため One Minus している。
    float halfT = thickness * 0.5;
    alpha = 1.0 - smoothstep(halfT, halfT + softness, edge);

    // クアッドの外接円(0.5)より外（四隅）は描かない。はみ出しの四角を防ぐ保険。
    alpha *= step(d, 0.5);
}

#endif // SHOCKWAVE_RING_INCLUDED
