using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの攻撃の予告（いつ・どこに当たるか）を描く。ボスのルートに BossView が実行時に付ける（シーンは触らない）。
    ///
    /// 【なぜ作ったか】2026-12-06 試遊「ヴァルガ・アルケイオンの攻撃が地味・いつ当たるか分からない」。撮影すると、
    ///   予告の光（Glint）は当たる 0.2〜0.4 秒前に小さく赤く光るだけで、剣がいつも赤いヴァルガ・床が赤い古竜戦で埋もれていた。
    ///   ユーザーが選んだ案：ヴァルガ＝A（白金の閃き）＋B（地面に斬る範囲の扇）、アルケイオン＝A（口の光の玉）＋C（床の赤を抑える）。
    ///
    /// 【何を描くか】
    ///   ・扇（<see cref="Style.Fan"/>）：構えた瞬間に足元から正面へ、斬る範囲の扇。中が満ちていき、満ちた時に当たる。当たったら一度光って消える。
    ///   ・閃き：当たる <see cref="BossModel.GlintLeadSeconds"/> 前から、当てる部位の先に白金の十字。直前に伸び、当たりで弾けて消える。
    ///   ・光の玉（<see cref="Style.Orb"/>）：ブレスの溜めの間、口に白金の玉が膨らむ。直前に十字の筋が伸びる。
    ///
    /// 【入力】Presenter が毎フレーム「最初の当たりまでの残り秒（無ければ -1）・技の番号・部位名」を渡すだけ（<see cref="Tick"/>）。
    ///   判定や AI には触らない＝見た目だけ。残りの秒は BossModel.FirstHitIn（フェイント・溜めの間は -1 で出さない＝嘘の予告をしない）。
    /// </summary>
    public sealed class BossTelegraphFx : MonoBehaviour
    {
        public enum Style { Fan, Orb }

        // 【扇の半分の角度】度。剣の横薙ぎ・振り下ろしをまとめて覆う幅。広すぎると「どこでも当たる」に見えるので 65°（全体 130°）。
        const float FanHalfAngleDeg = 65f;
        // 【突進の扇の半分の角度】度。踏み込みの大きい技は細長い楔にして「この筋を突っ込んでくる」を見せる。
        // 2026-12-06 撮影：突進技（踏み込み十数 m）に 130° の扇を出したら画面の地面がほとんど橙に塗られ、どこへ避けるか読めなかった。
        const float LungeHalfAngleDeg = 22f;
        // 【突進とみなす踏み込み】m。これより長く踏み込む技は楔で出す。
        const float LungeThreshold = 3f;
        // 【扇の半径の足し】m。技の間合い（Range.y）＋踏み込み（LungeDistance）に、剣の長さの分を足す。
        const float FanReachExtra = 1.5f;
        // 【扇の半径の上限】m。間合いの広い技でも画面を塗り潰さない長さ（カメラ距離 8〜10m の手前まで）。
        const float FanReachMax = 9f, LungeReachMax = 16f;
        // 当たった時の光（秒）と、消えるまで（秒）。
        const float FlashSeconds = 0.12f, FadeSeconds = 0.25f;
        // 閃きの大きさ（m）：見え始め → 当たる瞬間。遠い・大きいボスは体の大きさで掛ける。
        const float GlintSizeStart = 1.2f, GlintSizeEnd = 3.2f;
        // 光の玉の大きさ（m）：溜めの始め → 終わり。
        const float OrbSizeStart = 1.0f, OrbSizeEnd = 3.4f;

        BossView _view;
        Style _style;
        GameObject _fan, _flare;
        MeshRenderer _fanRenderer, _flareRenderer;
        MaterialPropertyBlock _mpb;

        int _attack = -1;
        float _total;      // 予告を出し始めた時の残り秒（扇の満ち具合の分母）
        float _lastIn = -1f;
        float _afterHit = -1f; // 当たってからの秒（-1＝予告中でない）
        Vector3 _flarePos;

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int HalfAngleId = Shader.PropertyToID("_HalfAngle");
        static readonly int SizeId = Shader.PropertyToID("_Size");
        static readonly int OrbId = Shader.PropertyToID("_Orb");
        static readonly int RaysId = Shader.PropertyToID("_Rays");
        static readonly int SpinId = Shader.PropertyToID("_Spin");

        /// <summary>表示名から予告の型を決めて付ける。全章のボス・使徒・聖骸へ白金の十字閃きを付ける（赤い扇 Quad は出さない）。</summary>
        public static BossTelegraphFx AttachFor(BossView view, string displayName)
        {
            Style style = Style.Orb;
            var flareMat = Resources.Load<Material>("BossFx/TelegraphFlare");
            if (flareMat == null) return null; // 素材が無ければ今まで通り
            var fx = view.gameObject.AddComponent<BossTelegraphFx>();
            fx.Init(view, style, null, flareMat);
            return fx;
        }

        void Init(BossView view, Style style, Material fanMat, Material flareMat)
        {
            _view = view;
            _style = style;
            _mpb = new MaterialPropertyBlock();
            // 親子にしない：ボスは拡大されていることがあり、扇の大きさ（m）がずれる。毎フレーム位置だけ合わせる。
            if (style == Style.Fan) _fan = MakeQuad("TelegraphFan", fanMat, out _fanRenderer);
            _flare = MakeQuad("TelegraphFlare", flareMat, out _flareRenderer);
        }

        static GameObject MakeQuad(string name, Material mat, out MeshRenderer renderer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        void OnDestroy()
        {
            if (_fan != null) Destroy(_fan);
            if (_flare != null) Destroy(_flare);
        }

        /// <summary>
        /// 毎フレーム。firstHitIn＝最初の当たりまでの残り秒（予告しない時は -1）、attack＝技の番号、part＝当てる部位名。
        /// </summary>
        public void Tick(float firstHitIn, int attack, string part)
        {
            float dt = Time.deltaTime;
            bool telegraphing = firstHitIn > 0f;

            if (telegraphing)
            {
                // 新しい技・同じ技のやり直し（残りが増えた）なら、ここを満ち具合の始まりにする。
                if (attack != _attack || _lastIn < 0f || firstHitIn > _lastIn + 0.05f) _total = Mathf.Max(firstHitIn, 0.05f);
                _attack = attack;
                _afterHit = -1f;
            }
            else if (_lastIn > 0f && _lastIn < 0.2f)
            {
                _afterHit = 0f; // 残りが 0 に届いて予告が終わった＝当たり区間が開いた
            }
            else if (_lastIn > 0f)
            {
                Hide(); // 当たる前に予告が消えた（怯み・倒れた・フェイントへ切り替え）＝光らせずに消す
            }
            _lastIn = firstHitIn;

            if (_afterHit >= 0f) _afterHit += dt;
            if (!telegraphing && (_afterHit < 0f || _afterHit > FlashSeconds + FadeSeconds))
            {
                Hide();
                return;
            }

            float progress = telegraphing ? 1f - Mathf.Clamp01(firstHitIn / _total) : 1f;
            float fade = _afterHit < 0f ? 1f : 1f - Mathf.Clamp01((_afterHit - FlashSeconds) / FadeSeconds);
            float flash = _afterHit < 0f ? 0f : 1f - Mathf.Clamp01(_afterHit / FlashSeconds);

            if (_style == Style.Fan) UpdateFan(attack, progress, fade, flash);
            UpdateFlare(firstHitIn, telegraphing, part, progress, fade);
        }

        void UpdateFan(int attack, float progress, float fade, float flash)
        {
            var attacks = _view.Attacks;
            if (attacks == null || attack < 0 || attack >= attacks.Count) { _fan.SetActive(false); return; }
            var def = attacks[attack];
            bool lunge = def.LungeDistance >= LungeThreshold;
            float reach = Mathf.Min(def.Range.y + def.LungeDistance + FanReachExtra, lunge ? LungeReachMax : FanReachMax);
            float halfAngle = lunge ? LungeHalfAngleDeg : FanHalfAngleDeg;
            Vector3 feet = _view.SnapToGround(_view.Position);
            Vector3 fwd = _view.Forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            // Quad は +Y が UV の上。寝かせて（X 軸 90°）、UV の上＝ボスの正面になるよう Y 軸で回す。
            _fan.transform.SetPositionAndRotation(feet + Vector3.up * 0.06f,
                Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(90f, 0f, 0f));
            _fan.transform.localScale = new Vector3(reach * 2f, reach * 2f, 1f);
            _fanRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(ProgressId, progress);
            _mpb.SetFloat(AlphaId, fade);
            _mpb.SetFloat(FlashId, flash);
            _mpb.SetFloat(HalfAngleId, halfAngle * Mathf.Deg2Rad);
            _fanRenderer.SetPropertyBlock(_mpb);
            if (!_fan.activeSelf) _fan.SetActive(true);
        }

        void UpdateFlare(float firstHitIn, bool telegraphing, string part, float progress, float fade)
        {
            float lead = BossModel.GlintLeadSeconds;
            float scale = Mathf.Max(1f, _view.BodyScale);
            float size, orb, rays;
            if (_style == Style.Orb)
            {
                // ブレス以外（爪・尻尾）は口の玉を出さない（扇の無い古竜は閃きだけ）。
                bool breath = part == "Breath";
                if (telegraphing && !breath && firstHitIn > lead) { _flare.SetActive(false); return; }
                float near = telegraphing ? 1f - Mathf.Clamp01(firstHitIn / lead) : 1f;
                size = breath ? Mathf.Lerp(OrbSizeStart, OrbSizeEnd, progress) : Mathf.Lerp(GlintSizeStart, GlintSizeEnd, near);
                orb = breath ? Mathf.Lerp(0.25f, 0.9f, progress) : 0.3f;
                rays = Mathf.SmoothStep(0f, 1f, near);
            }
            else
            {
                // 閃きは当たる lead 秒前から。それより前は扇だけ。
                if (telegraphing && firstHitIn > lead) { _flare.SetActive(false); return; }
                float near = telegraphing ? 1f - Mathf.Clamp01(firstHitIn / lead) : 1f;
                size = Mathf.Lerp(GlintSizeStart, GlintSizeEnd, near);
                orb = 0.3f;
                rays = Mathf.Lerp(0.4f, 1f, near);
            }
            // 当たった後は弾けて広がりながら消える。
            if (!telegraphing) size *= 1f + (1f - fade) * 0.6f;

            if (telegraphing) _flarePos = PartPoint(part);
            _flare.transform.position = _flarePos;
            _flareRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(SizeId, size * scale);
            _mpb.SetFloat(OrbId, orb);
            _mpb.SetFloat(RaysId, rays);
            _mpb.SetFloat(AlphaId, fade);
            _mpb.SetFloat(SpinId, Time.time * 0.6f); // ゆっくり回して「生きている光」に（止まった十字は UI の印に見える）
            _flareRenderer.SetPropertyBlock(_mpb);
            if (!_flare.activeSelf) _flare.SetActive(true);
        }

        /// <summary>予告を出す場所：ブレスは口、それ以外は当てる部位の先端（剣の切っ先・爪の先）。</summary>
        Vector3 PartPoint(string part)
        {
            if (part == "Breath") return _view.MuzzlePosition;
            return _view.TryGetPartTip(part, out var tip) ? tip : _view.MuzzlePosition;
        }

        void Hide()
        {
            _afterHit = -1f;
            if (_fan != null && _fan.activeSelf) _fan.SetActive(false);
            if (_flare != null && _flare.activeSelf) _flare.SetActive(false);
        }
    }
}
