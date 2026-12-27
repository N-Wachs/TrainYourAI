using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>All machines and their jobs. Placeholder, package H builds the page.</summary>
public partial class MachinesPage : InterfacePage
{
    private Pc? _chosen;

    public MachinesPage(PcInterface host) : base(host)
    {
    }

    public void ChooseMachine(Pc pc) => _chosen = pc;

    public override void Refresh()
    {
    }
}
