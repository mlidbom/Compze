using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.IntegrationSpecifications.ProcessHandover;

interface IVocabTevent : ITevent
{
   interface IMeaningChanged : IVocabTevent;
}

sealed class VocabMeaningChanged : IVocabTevent.IMeaningChanged;
