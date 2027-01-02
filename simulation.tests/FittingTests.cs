using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Where a part goes, what it replaces and what speaks against buying it.</summary>
public class FittingTests
{
    private readonly Game _game = TestGames.Create();

    private Pc First => _game.State.Pcs[0];

    [Fact]
    public void AGpuGoesIntoAFreeSlotOrReplacesAWeakerOne()
    {
        Pc pc = TestGames.AddMachine(_game, 2);
        Assert.True(_game.CountGpuSlots(pc) > 2);
        Assert.Equal(1, _game.FindUsefulSlot(pc, Gpu(0)));
        // A weak GPU in a free slot is no goal of the game, but the screwdriver puts it in.
        Assert.False(_game.IsImprovement(pc, Gpu(0)));
        Assert.Null(_game.FindReplaced(pc, PartKinds.Gpu));

        for (int slot = 1; slot < _game.CountGpuSlots(pc); slot++)
        {
            pc.Gpus[slot] = Gpu(slot == 2 ? 1 : 3);
        }

        Assert.Equal(2, _game.FindUsefulSlot(pc, Gpu(2)));
        Assert.Null(_game.FindUsefulSlot(pc, Gpu(1)));
        Assert.Equal(Gpu(1), _game.FindReplaced(pc, PartKinds.Gpu));
    }

    [Fact]
    public void OtherPartsOnlyReplaceALowerTier()
    {
        First.Parts[PartKinds.Ram] = new PartId(PartKinds.Ram, 1, 0);
        Assert.Null(_game.FindUsefulSlot(First, new PartId(PartKinds.Ram, 1, 1)));
        Assert.Equal(-1, _game.FindUsefulSlot(First, new PartId(PartKinds.Ram, 2, 0)));
        Assert.Equal(new PartId(PartKinds.Ram, 1, 0), _game.FindReplaced(First, PartKinds.Ram));
        First.Parts.Remove(PartKinds.Ram);
        Assert.Equal(-1, _game.FindUsefulSlot(First, new PartId(PartKinds.Ram, 0, 0)));
        Assert.Null(_game.FindReplaced(First, PartKinds.Ram));
    }

    [Fact]
    public void AModuleGoesIntoAFreeBayOrReplacesTheWeakestOfItsKind()
    {
        Pc server = TestGames.AddMachine(_game, 2, 2, PartForms.Server);
        Assert.Equal(2, Game.FindBay(server, PartKinds.Ram));
        Assert.Equal(2, _game.FindUsefulSlot(server, Module(PartKinds.Ram, 0)));
        Assert.Null(_game.FindReplaced(server, PartKinds.Ram));

        server.Bays = [Module(PartKinds.Gpu, 2), Module(PartKinds.Gpu, 1), Module(PartKinds.Ssd, 0), Module(PartKinds.Gpu, 1), Module(PartKinds.Gpu, 3)];
        Assert.Equal(1, Game.FindBay(server, PartKinds.Gpu));
        Assert.Equal(1, _game.FindUsefulSlot(server, Module(PartKinds.Gpu, 2)));
        Assert.Null(_game.FindUsefulSlot(server, Module(PartKinds.Gpu, 1)));
        Assert.Equal(Module(PartKinds.Gpu, 1), _game.FindReplaced(server, PartKinds.Gpu));
        Assert.Equal(-1, Game.FindBay(server, PartKinds.Ram));
        Assert.Null(_game.FindUsefulSlot(server, Module(PartKinds.Ram, 5)));
        Assert.Null(_game.FindReplaced(server, PartKinds.Ram));

        // Power and network have a place of their own.
        Assert.Equal(server.Parts[PartKinds.Psu], _game.FindReplaced(server, PartKinds.Psu));
        Assert.Null(_game.FindUsefulSlot(server, Module(PartKinds.Network, 0)));
        Assert.Equal(-1, _game.FindUsefulSlot(server, Module(PartKinds.Network, 1)));
    }

    [Fact]
    public void AnotherPartNeedsAFreePlaceAndASpareOne()
    {
        Pc pc = TestGames.AddMachine(_game, 1);
        Assert.False(_game.CanInstallAnother(pc, Gpu(1)));
        _game.State.Inventory.Add(Gpu(1));
        Assert.True(_game.CanInstallAnother(pc, Gpu(1)));
        Assert.False(_game.CanInstallAnother(pc, Gpu(2)));
        for (int slot = 0; slot < _game.CountGpuSlots(pc); slot++)
        {
            pc.Gpus[slot] = Gpu(1);
        }

        Assert.False(_game.CanInstallAnother(pc, Gpu(1)));

        // There is only one place for the other parts, and none for parts of a PC in a server.
        _game.State.Inventory.Add(new PartId(PartKinds.Ram, 1, 0));
        Assert.False(_game.CanInstallAnother(pc, new PartId(PartKinds.Ram, 1, 0)));

        Pc server = TestGames.AddMachine(_game, 1, 4, PartForms.Server);
        _game.State.Inventory.AddRange([Module(PartKinds.Gpu, 1), Module(PartKinds.Psu, 1)]);
        Assert.True(_game.CanInstallAnother(server, Module(PartKinds.Gpu, 1)));
        Assert.False(_game.CanInstallAnother(server, Module(PartKinds.Psu, 1)));
        server.Bays[4] = Module(PartKinds.Ram, 0);
        Assert.False(_game.CanInstallAnother(server, Module(PartKinds.Gpu, 1)));
    }

    /// <summary>A guest still sees the part that was just installed, so one of the parts and one of the places do not count.</summary>
    [Fact]
    public void ForAGuestThePartIsStillOnItsWay()
    {
        Game copy = Game.CreateCopy(TestGames.Data, new StateSender(_game).CreateFull(), _ => { });
        Pc server = Pc.CreateServer();
        copy.State.Pcs.Add(server);
        copy.State.Inventory.Add(Module(PartKinds.Gpu, 1));
        Assert.False(copy.CanInstallAnother(server, Module(PartKinds.Gpu, 1)));
        copy.State.Inventory.Add(Module(PartKinds.Gpu, 1));
        Assert.True(copy.CanInstallAnother(server, Module(PartKinds.Gpu, 1)));
        server.Bays = [.. Enumerable.Repeat(Module(PartKinds.Ram, 0), 4), null];
        Assert.False(copy.CanInstallAnother(server, Module(PartKinds.Gpu, 1)));
    }

    [Fact]
    public void TheShopWarnsAboutTooLittlePower()
    {
        Assert.Null(_game.GetBuyWarning(new PartId(PartKinds.Ssd, 1, 0), First));

        double now = _game.GetPcWatts(First);
        double added = _game.Parts.Get(Gpu(6)).Watts - _game.Parts.Get(First.Gpus[0]!).Watts;
        Assert.Equal($"Power supply too weak for {NumberTexts.Watts(now + added)}", _game.GetBuyWarning(Gpu(6), First));

        First.Parts[PartKinds.Psu] = new PartId(PartKinds.Psu, 12, 0);
        now = _game.GetPcWatts(First);
        Assert.Equal($"Fuse too small for {NumberTexts.Watts(now + added)}", _game.GetBuyWarning(Gpu(6), First));
        _game.State.FuseLevel = 12;
        Assert.Null(_game.GetBuyWarning(Gpu(6), First));

        // Machines that are switched off count as well.
        _game.State.FuseLevel = 0;
        double spare = _game.FuseWatts - now;
        Pc other = TestGames.AddMachine(_game, 8);
        _game.State.FuseLevel = 0;
        other.IsOn = false;
        Assert.True(_game.GetPcWatts(other) > spare);
        Assert.StartsWith("Fuse too small for ", _game.GetBuyWarning(Gpu(3), First), StringComparison.Ordinal);

        First.Gpus[0] = Gpu(9);
        Assert.Equal($"PC 1 needs {NumberTexts.Watts(_game.GetPcWatts(First))}", _game.GetBuyWarning(new PartId(PartKinds.Psu, 0, 0), First));
    }

    [Fact]
    public void TheShopWarnsAboutMissingPlaces()
    {
        _game.State.FuseLevel = 12;
        var empty = new Pc();
        _game.State.Pcs.Add(empty);
        Assert.Equal("Needs a motherboard first", _game.GetBuyWarning(Gpu(0), empty));

        int bestBoard = TestGames.Data.GetKind(PartKinds.Board).Tiers.Count - 1;
        First.Parts[PartKinds.Psu] = new PartId(PartKinds.Psu, 12, 0);
        int fits = _game.Parts.Get(First.Parts[PartKinds.Case]).Fits;
        Assert.Equal($"The case has only room for {fits} GPUs", _game.GetBuyWarning(new PartId(PartKinds.Board, bestBoard, 0), First));

        Pc server = TestGames.AddMachine(_game, 1, 5, PartForms.Server);
        Assert.Equal("No rack has a bay for it", _game.GetBuyWarning(Module(PartKinds.Ram, 0), server));
        Assert.Null(_game.GetBuyWarning(Module(PartKinds.Network, 1), server));
        _game.State.Pcs.Add(Pc.CreateServer());
        Assert.Null(_game.GetBuyWarning(Module(PartKinds.Ssd, 0), server));
    }

    [Theory]
    [InlineData(450, "450 W")]
    [InlineData(99_999, "99,999 W")]
    [InlineData(150_000, "150 kW")]
    [InlineData(2_440_000, "2.4 MW")]
    public void WattsStayShort(double watts, string expected) => Assert.Equal(expected, NumberTexts.Watts(watts));

    private static PartId Gpu(int tier) => new(PartKinds.Gpu, tier, 0);

    private static PartId Module(string kind, int tier) => new(kind, tier, 0, PartForms.Server);
}
