using R3;
using UnityEngine;

namespace Shun0.Foundations
{
    public abstract class ReactiveView : MonoBehaviour, System.IDisposable
    {
        protected CompositeDisposable Disposables { get; } = new();

        protected virtual void OnDestroy() => Disposables.Dispose();

        void System.IDisposable.Dispose() => Disposables.Dispose();
    }
}
