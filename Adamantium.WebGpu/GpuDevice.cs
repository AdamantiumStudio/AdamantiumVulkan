using System;

namespace Adamantium.WebGpu;

public sealed partial class GpuDevice
{
    private Action<GpuError> _uncapturedError;
    private bool _listens;

    /// <summary>Raised for an error no error scope took; the error is disposed once it was told.</summary>
    public event Action<GpuError> UncapturedError
    {
        add
        {
            if (!_listens) GpuPage.ListenForErrors(Commands.Reach(this), RaiseUncapturedError);
            _listens = true;
            _uncapturedError += value;
        }
        remove => _uncapturedError -= value;
    }

    private void RaiseUncapturedError(int id)
    {
        using var error = GpuError.From(Commands, id);
        _uncapturedError?.Invoke(error);
    }
}
