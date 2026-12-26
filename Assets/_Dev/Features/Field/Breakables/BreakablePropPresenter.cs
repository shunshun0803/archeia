using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 壊せるフィールド小道具（<see cref="BreakablePropView"/>）を束ねる Presenter（VContainer エントリポイント）。
    ///
    /// 【責務】
    ///  ・シーン内の有効な BreakablePropView の破壊イベントを購読
    ///  ・破壊時に灯片（＝経験値）を <see cref="CombatEventHub.PublishEmbers"/> で配り、
    ///    種類に応じた微量 HP 回復と破壊効果音を鳴らす
    ///  ・灯火台で休んだ／復活したときに壊れた小道具を復元し、周回・再挑戦でも再び斬って壊せるようにする
    /// </summary>
    public sealed class BreakablePropPresenter : IStartable, IDisposable
    {
        readonly CombatEventHub _events;
        readonly PlayerHealthModel _health;
        readonly IPlayerView _playerView;
        readonly ISoundPlayer _sound;
        readonly List<BreakablePropView> _bound = new();
        readonly CompositeDisposable _disposables = new();

        public BreakablePropPresenter(CombatEventHub events, PlayerHealthModel health, IPlayerView playerView, ISoundPlayer sound)
        {
            _events = events;
            _health = health;
            _playerView = playerView;
            _sound = sound;
        }

        public void Start()
        {
            for (int i = 0; i < BreakablePropView.Active.Count; i++)
            {
                var view = BreakablePropView.Active[i];
                if (view == null) continue;
                view.Broken += OnBroken;
                _bound.Add(view);
            }

            // 灯火台で休んだ・復活したときに壊れた小道具を元に戻す（再挑戦でもまた斬って楽しい）。
            _events.PlayerRespawned
                .Subscribe(_ => RestoreAll())
                .AddTo(_disposables);
            _events.GameCues
                .Where(c => c == GameCue.Rest)
                .Subscribe(_ => RestoreAll())
                .AddTo(_disposables);
        }

        void OnBroken(BreakablePropView view, Vector3 pos)
        {
            var kind = view.Kind;
            int embers = BreakablePropRules.Embers(kind);
            if (embers > 0) _events.PublishEmbers(embers, pos);

            float heal = BreakablePropRules.HealAmount(kind);
            if (heal > 0f && _playerView != null)
            {
                _health.Heal(heal, _playerView.DamageSettings);
            }

            // 種類ごとの手触り音：結晶は硬質な破砕＋きらめき、壺・木箱は重い打撃＋崩れ音。
            if (kind == BreakableKind.EmberCrystal)
            {
                _sound.Play(SoundId.EnemyGuardBreak, pos, 0.85f);
                _sound.Play(SoundId.Heal, pos, 0.5f);
            }
            else
            {
                _sound.Play(SoundId.HitHeavyLayer, pos, 0.75f);
                _sound.Play(SoundId.EnemyGuardBreak, pos, 0.55f);
            }
        }

        void RestoreAll()
        {
            for (int i = 0; i < _bound.Count; i++)
            {
                if (_bound[i] != null) _bound[i].Restore();
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _bound.Count; i++)
            {
                if (_bound[i] != null) _bound[i].Broken -= OnBroken;
            }
            _bound.Clear();
            _disposables.Dispose();
        }
    }
}
