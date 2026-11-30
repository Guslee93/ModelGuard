using System.Collections.Concurrent;
using Autodesk.Revit.UI;

namespace ModelGuard.Services;

/// <summary>
/// Lets the modeless dashboard run code in Revit's API context.
/// Revit only allows API calls on its own thread at moments it chooses, so the window queues work here
/// and Revit calls Execute when it is ready (the ExternalEvent pattern).
/// </summary>
public sealed class RevitDispatcher : IDisposable
{
    private readonly Handler _handler = new();
    private readonly ExternalEvent _event;

    /// <summary>Must be created inside a valid API context, e.g. from an IExternalCommand.</summary>
    public RevitDispatcher() => _event = ExternalEvent.Create(_handler);

    public void Run(Action<UIApplication> action)
    {
        _handler.Queue.Enqueue(action);
        _event.Raise();
    }

    public void Dispose() => _event.Dispose();

    private class Handler : IExternalEventHandler
    {
        public ConcurrentQueue<Action<UIApplication>> Queue { get; } = new();

        public void Execute(UIApplication app)
        {
            while (Queue.TryDequeue(out Action<UIApplication>? action))
            {
                try { action(app); }
                catch (Exception ex) { TaskDialog.Show("ModelGuard", "Unexpected error: " + ex.Message); }
            }
        }

        public string GetName() => "ModelGuard";
    }
}
