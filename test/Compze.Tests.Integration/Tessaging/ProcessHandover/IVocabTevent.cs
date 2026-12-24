using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.Integration.Tessaging.ProcessHandover;

interface IVocabTevent : ITevent
{
   interface IMeaningChanged : IVocabTevent;
}

sealed class VocabMeaningChanged : IVocabTevent.IMeaningChanged;
