using System.Text.Json.Serialization;

namespace TrainYourAI.Simulation.Training;

/// <summary>One change of the <see cref="TrainingPlan"/>. In a lobby a guest sends it to the host.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$")]
[JsonDerivedType(typeof(UseDataset), "dataset")]
[JsonDerivedType(typeof(UseMachine), "machine")]
[JsonDerivedType(typeof(UseTokenizer), "tokenizer")]
[JsonDerivedType(typeof(GrabSlider), "grab")]
[JsonDerivedType(typeof(MoveSlider), "move")]
[JsonDerivedType(typeof(ReleaseSlider), "release")]
public abstract record PlanEdit;

/// <param name="IsUsed">Not just the opposite of before, because two players can click at the same moment.</param>
public sealed record UseDataset(string Id, bool IsUsed) : PlanEdit;

/// <param name="Machine">Place in the list of machines.</param>
public sealed record UseMachine(int Machine) : PlanEdit;

public sealed record UseTokenizer(int Id) : PlanEdit;

/// <summary>Only whoever holds a slider can move it. The first one gets it.</summary>
/// <param name="Slider"><see cref="TrainingPlan.SizeSlider"/> or the id of a dataset.</param>
public sealed record GrabSlider(string Slider) : PlanEdit;

/// <param name="Share">0 to 1.</param>
public sealed record MoveSlider(string Slider, double Share) : PlanEdit;

public sealed record ReleaseSlider(string Slider) : PlanEdit;

/// <summary>The whole plan, as the host sends it.</summary>
/// <param name="Machine">-1 for none.</param>
public sealed record PlanState(int Machine, double Size, int Tokenizer, List<PlanShare> Mix, List<SliderHold> Holds);

/// <param name="Share">In percent.</param>
public sealed record PlanShare(string Id, double Share);

/// <summary>This player moves this slider right now.</summary>
public sealed record SliderHold(string Slider, int Player);
