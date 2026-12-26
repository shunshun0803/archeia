using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Shun0.Foundations.UI
{
    public sealed class CustomButton : MonoBehaviour
    {
        [SerializeField] Button _button;
        [SerializeField, Min(0)] float _throttleMs = 500f;

        public Observable<Unit> OnClicked =>
            _button.OnClickAsObservable()
                   .ThrottleFirst(TimeSpan.FromMilliseconds(_throttleMs));

        public bool Interactable
        {
            get => _button.interactable;
            set => _button.interactable = value;
        }

        // async ハンドラをバインドする。実行中はボタンを無効化し、追加クリックは Drop する。
        // ライフタイム管理は呼び出し側で AddTo(destroyCancellationToken) または AddTo(Disposables) を使う。
        // token は R3 がサブスクリプション解除時にキャンセルする内部トークン。
        public IDisposable BindAsyncClick(Func<CancellationToken, UniTask> handler)
        {
            return _button.OnClickAsObservable()
                .SubscribeAwait(async (_, token) =>
                {
                    _button.interactable = false;
                    try
                    {
                        await handler(token);
                    }
                    finally
                    {
                        if (this != null) _button.interactable = true;
                    }
                }, AwaitOperation.Drop);
        }
    }
}
