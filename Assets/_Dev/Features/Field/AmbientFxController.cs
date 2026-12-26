using System;
using TinkerTinker.GameFlow;
using UnityEngine;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 第 1 章の「環境の生き物らしさ」（灯火台の熾火・遺跡の光の粒・拠点の渦・蛍・落ち葉）をまとめて管理する小さな制御役。
    /// 組み立ては Field/Editor/AmbientFxBuilder（メニュー Tinker/Field/Build Chapter 1 Ambient FX）。
    ///
    /// 【責務・設計意図】
    /// 環境演出は数が多い（20 個前後の ParticleSystem）のに、見えているのは常に 1〜2 か所。
    /// 毎フレーム全部を回すと無駄なので、0.25 秒おきにカメラとの距離を測り、遠い物は GameObject ごと SetActive(false) にして
    /// 粒の計算も描画も止める（予算 0.5ms 未満のための“距離カリング”）。近づくと再開（ParticleSystem は Prewarm 設定で最初から粒がある）。
    ///  ・灯火台の熾火は「灯っている時だけ」（Bonfire.IsLit）。
    ///  ・陽炎の板（Tinker/ImpactDistort _Mode 2）はカメラへ向ける（Y 軸まわりだけ。縦に立ったまま）。
    /// 距離の判定は水平＋垂直の実距離の 2 乗（sqrt を避ける）。
    ///
    /// TODO: 時間帯（FieldTimeOfDay）の昼は蛍と光の粒を止める。
    /// </summary>
    public sealed class AmbientFxController : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("距離で切り替える GameObject（ParticleSystem や陽炎の板を子に持つ）")]
            public GameObject Root;
            [Tooltip("距離を測る中心（ワールド座標）")]
            public Vector3 Center;
            [Tooltip("この距離(m)より遠いと止める")]
            public float CullDistance = 60f;
            [Tooltip("灯火台の熾火：灯っている時だけ動かす（未設定なら距離だけで判定）")]
            public Bonfire Bonfire;
            [Tooltip("カメラへ向ける陽炎の板（未設定なら向けない）")]
            public Transform Billboard;
        }

        [SerializeField] Entry[] _entries = Array.Empty<Entry>();
        [Tooltip("距離判定の間隔(秒)")]
        [SerializeField] float _interval = 0.25f;

        Camera _cam;
        float _timer;

        public Entry[] Entries { get => _entries; set => _entries = value; }

        void OnEnable() => _timer = 0f; // 有効化したらすぐ 1 回判定する

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = _interval;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            Vector3 cp = _cam.transform.position;
            foreach (var e in _entries)
            {
                if (e == null || e.Root == null) continue;
                bool near = (e.Center - cp).sqrMagnitude < e.CullDistance * e.CullDistance;
                bool on = near && (e.Bonfire == null || e.Bonfire.IsLit);
                if (e.Root.activeSelf != on) e.Root.SetActive(on);
            }
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            Vector3 cp = _cam.transform.position;
            foreach (var e in _entries)
            {
                if (e == null || e.Billboard == null || e.Root == null || !e.Root.activeInHierarchy) continue;
                Vector3 to = e.Billboard.position - cp;
                to.y = 0f; // 縦に立ったまま Y 軸まわりだけでカメラへ向ける
                if (to.sqrMagnitude > 1e-4f) e.Billboard.rotation = Quaternion.LookRotation(to, Vector3.up);
            }
        }
    }
}
