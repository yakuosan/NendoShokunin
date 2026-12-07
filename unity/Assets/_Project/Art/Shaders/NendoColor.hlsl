// 色を奪われた世界（R-ART-02、R-WORLD-03、T-105）。すべての世界の質感で使う。
// _NendoGreyOn が 1 のとき、色の泉の輪（_ColorSpots：xyz 中心、w 半径）の外は灰色になる。
// ColorRestoreLogic.Colorness と同じ計算。
#ifndef NENDO_COLOR_INCLUDED
#define NENDO_COLOR_INCLUDED

float4 _ColorSpots[6];      // xyz 泉の位置、w 今の半径（0 ならまだ戻っていない）
float4 _ColorSpotGlow[6];   // x 境目の光の強さ（広がっている間だけ 1）
float _NendoGreyOn;         // 1：色を奪われた世界の決まりを使う
float _ColorEdge;           // 境目のぼかしの幅（m）

float NendoColorness(float3 p)
{
    float c = 0;
    [unroll] for (int i = 0; i < 6; i++)
    {
        float r = _ColorSpots[i].w;
        if (r > 0)
        {
            float d = distance(p.xz, _ColorSpots[i].xz);
            c = max(c, saturate((r - d) / max(_ColorEdge, 0.01)));
        }
    }
    return c;
}

// 境目の光（色の輪が広がっている間だけ）
float NendoEdgeGlow(float3 p)
{
    float g = 0;
    [unroll] for (int i = 0; i < 6; i++)
    {
        float r = _ColorSpots[i].w;
        if (r > 0 && _ColorSpotGlow[i].x > 0)
        {
            float d = distance(p.xz, _ColorSpots[i].xz);
            g = max(g, saturate(1 - abs(d - r) / max(_ColorEdge, 0.01)) * _ColorSpotGlow[i].x);
        }
    }
    return g;
}

// 色を抜く量。matGrey は質感ごとの抜き方、worldGrey は「世界の決まりで灰色になるか」（粘土の住人と道具は 0）
float3 NendoApplyGrey(float3 albedo, float3 posWS, float matGrey, float worldGrey)
{
    float grey = saturate(matGrey + worldGrey * _NendoGreyOn * (1 - NendoColorness(posWS)));
    float g = dot(albedo, float3(0.299, 0.587, 0.114));
    float3 c = lerp(albedo, g.xxx * 1.05, grey);
    c += worldGrey * _NendoGreyOn * NendoEdgeGlow(posWS) * float3(1.0, 0.92, 0.7) * 0.35;  // 色が戻る輪のきらめき
    return c;
}
#endif
