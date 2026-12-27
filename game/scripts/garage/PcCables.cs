using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// The cables inside a PC. They connect by themselves as soon as board and power supply are in and no part moves any more,
/// and disappear as soon as something is changed.
/// </summary>
public sealed class PcCables(PcView view)
{
    private static readonly string[] Models = ["cable_board", "cable_board_old", "cable_gpu", "cable_gpu_old", "cable_psu"];

    private static bool? _hasModels;

    private bool _areConnected;

    private static bool HasModels => _hasModels ??= Models.All(name => ResourceLoader.Exists($"res://models/parts/{name}.glb"));

    /// <summary>Call after every change of the parts.</summary>
    public void Disconnect()
    {
        if (view.GetPart(PartKinds.Case) is not { } pcCase)
        {
            _areConnected = false;
            return;
        }

        if (_areConnected)
        {
            PartMaterials.RemoveCables(pcCase.Model);
            _areConnected = false;
        }

        PartMaterials.FitCase(
            pcCase.Model,
            Enumerable.Range(0, view.Pc.Gpus.Count).Where(slot => view.Pc.Gpus[slot] != null).Select(slot => slot + 1),
            view.Pc.Parts.TryGetValue(PartKinds.Cooler, out PartId? cooler) ? PartModels.GetFileName(cooler) : null);
    }

    /// <summary>Returns true if cables were connected just now.</summary>
    public bool ConnectIfPossible()
    {
        if (_areConnected || !HasModels
            || view.GetPart(PartKinds.Case) is not { } pcCase
            || view.GetPart(PartKinds.Board) is not { } board
            || view.GetPart(PartKinds.Psu) is not { } psu)
        {
            return false;
        }

        _areConnected = true;
        PartMaterials.ConnectCables(
            pcCase.Model,
            PartModels.GetFileName(pcCase.Part, view.Index == 0),
            PartModels.GetFileName(board.Part),
            PartModels.GetFileName(psu.Part),
            [.. view.Pc.Gpus.Select(gpu => gpu == null ? null : PartModels.GetFileName(gpu))]);
        return true;
    }
}
