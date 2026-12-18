using JetBrains.Annotations;

namespace Shipment.Application.Common;

/// <summary>
/// The handler of one slice: the use case itself, called by its endpoint, a page or the runner.
/// <see cref="ApplicationSetup"/> finds and registers every one - a new slice never changes Program.cs.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)] // Created by DI.
public interface IHandler;
