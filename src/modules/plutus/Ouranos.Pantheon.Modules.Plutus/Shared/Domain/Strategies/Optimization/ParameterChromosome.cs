using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Algorithms.Genetic;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Optimization;

/// <summary>One candidate configuration: a value for every parameter in a <see cref="ParameterSpace" />.</summary>
public sealed class ParameterChromosome : IChromosome<double>
{
    /// <summary>Largest mutation step, as a share of the parameter's range.</summary>
    private const double MaxMutationStep = 0.15;

    private readonly double[] _genes;
    private readonly Random _random;

    /// <param name="space">The parameters this chromosome holds a value for.</param>
    /// <param name="random">
    ///     Drives mutation and crossover and is inherited by offspring; pass a seeded instance
    ///     to make a search reproducible.
    /// </param>
    public ParameterChromosome(ParameterSpace space, Random? random = null)
        : this(space, Guard.Against.Null(space).Seed, random ?? Random.Shared) { }

    private ParameterChromosome(ParameterSpace space, IEnumerable<double> genes, Random random)
    {
        Space = space;
        _random = random;
        _genes = [.. genes.Select((gene, i) => space.Parameters[i].Clamp(gene))];
    }

    public ParameterSpace Space { get; }

    public double[] Genes => [.. _genes];

    public StrategyConfiguration Configuration => Space.Build(_genes);

    public static ParameterChromosome CreateRandom(ParameterSpace space, Random? random = null)
    {
        Guard.Against.Null(space);

        var source = random ?? Random.Shared;
        return new ParameterChromosome(
            space,
            space.Parameters.Select(p => p.Min + (source.NextDouble() * (p.Max - p.Min))),
            source
        );
    }

    /// <summary>
    ///     Each gene mutates independently with probability <paramref name="mutationRate" />,
    ///     but at least one unlocked gene per call on average.
    /// </summary>
    public void Mutate(double mutationRate)
    {
        var free = Space.Parameters.Count(p => !p.IsLocked);
        if (free == 0)
        {
            return;
        }

        var probability = Math.Max(mutationRate, 1.0 / free);
        for (var i = 0; i < _genes.Length; i++)
        {
            var parameter = Space.Parameters[i];
            if (parameter.IsLocked || _random.NextDouble() >= probability)
            {
                continue;
            }

            var step =
                ((_random.NextDouble() * 2) - 1)
                * MaxMutationStep
                * (parameter.Max - parameter.Min);

            _genes[i] = parameter.Clamp(_genes[i] + step);
        }
    }

    public IChromosome<double> Crossover(IChromosome<double> other)
    {
        if (other is not ParameterChromosome partner || partner.Space != Space)
        {
            throw new InvalidOperationException(
                "Crossover partner must come from the same parameter space."
            );
        }

        return new ParameterChromosome(
            Space,
            _genes.Select((gene, i) => _random.NextDouble() < 0.5 ? gene : partner._genes[i]),
            _random
        );
    }
}
