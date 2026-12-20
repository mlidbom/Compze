using System.Globalization;
using Compze.Tessaging.Typermedia;

namespace Compze.Tests.AcrossMachines.Lab;

///<summary>Duration, concurrency, pauses and requested response size and delay for a <see cref="Conversation"/>.</summary>
sealed class ConversationOptions
{
   ///<summary>How long the conversation goes on. Null: until the process is killed.</summary>
   public TimeSpan? Duration { get; private set; }

   public TimeSpan PauseBetweenRounds { get; private set; } = TimeSpan.FromMilliseconds(500);

   ///<summary>How many tueries each round sends at once. More than one makes the client hold that many connections.</summary>
   public int TueriesPerRound { get; private set; } = 1;

   public int ResponsePayloadCharacters { get; private set; }

   public TimeSpan ResponseDelay { get; private set; } = TimeSpan.Zero;

   ///<summary>How long each tuery is given from the moment it is sent. Null: the navigator's own default.</summary>
   public TimeSpan? TueryTimeout { get; private set; }

   ///<summary>The deadline of a tuery sent now: null leaves it to the navigator.</summary>
   public RemoteCallDeadline? NewTueryDeadline => TueryTimeout is {} timeout ? new RemoteCallDeadline(timeout) : null;

   ///<summary>Reads the options from the command line's <c>--name value</c> pairs that follow the lab endpoint's address.</summary>
   public static ConversationOptions Parse(string[] namesAndValues)
   {
      if(namesAndValues.Length % 2 != 0) throw new ArgumentException($"Every option takes one value. Got: {string.Join(' ', namesAndValues)}");

      var options = new ConversationOptions();
      foreach(var nameAndValue in namesAndValues.Chunk(2))
      {
         var (name, value) = (nameAndValue[0], int.Parse(nameAndValue[1], CultureInfo.InvariantCulture));
         switch(name)
         {
            case "--for":                       options.Duration = TimeSpan.FromSeconds(value); break;
            case "--pause-between-rounds":      options.PauseBetweenRounds = TimeSpan.FromMilliseconds(value); break;
            case "--tueries-per-round":         options.TueriesPerRound = value; break;
            case "--answer-payload-characters": options.ResponsePayloadCharacters = value; break;
            case "--answer-after":              options.ResponseDelay = TimeSpan.FromMilliseconds(value); break;
            case "--deadline":                  options.TueryTimeout = TimeSpan.FromMilliseconds(value); break;
            default:                            throw new ArgumentException($"Unknown option: {name}");
         }
      }
      return options;
   }
}
