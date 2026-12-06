using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace Compze.Internals.Logging._private;

static class ExceptionMessageBuilder
{
   const string LineSeparator = "----------------------------------------------------";
   const string IndentWith = "   ";
   const int StartDepth = 1;
   public static string BuildExceptionLogMessage(Exception exception, Type type, string caller, string message)
   {
      var builder = new StringBuilder();

      builder.AppendLine(CultureInfo.InvariantCulture, $"""
                                                          ERROR: 
                                                          {IndentWith}Originator: {LogSourceFormatter.Format(type.Name, caller)}
                                                          {IndentWith}MESSAGE: {message} 
                                                          """);

      if(exception is AggregateException aggregateException)
      {
         builder.AppendLine(BuildAggregateExceptionMessage(aggregateException, depth: StartDepth));
      } else
      {
         builder.Append(BuildRegularExceptionMessage(exception, depth: StartDepth));
      }

      return builder.ToString();
   }

   static string BuildAggregateExceptionMessage(AggregateException aggregateException, int depth)
   {
      return $"""
              {LineSeparator} AggregateException
              StackTrace:
              {LineSeparator}
              {aggregateException.StackTrace}
              {LineSeparator}
              {BuildInnerExceptionsMessages(aggregateException.InnerExceptions, depth)}
              """.IndentToDepth(IndentWith, depth);
   }

   static string BuildInnerExceptionsMessages(ReadOnlyCollection<Exception> exceptions, int depth) =>
      exceptions.Select((exception, index) => $"""
                                               {LineSeparator} Inner Exception {index + 1}
                                               {(exception is AggregateException aggregateException ?
                                                    BuildAggregateExceptionMessage(aggregateException, 1) :
                                                    BuildRegularExceptionMessage(exception, depth + 1))}
                                               """)
                .Select(it => it.IndentToDepth("   ", depth))
                .Join(Environment.NewLine);

   static string BuildRegularExceptionMessage(Exception exception, int depth) =>
      $"""
          Type: {exception.GetType().FullName}
          Message:
          {LineSeparator}
          {exception.Message}
          {LineSeparator}
          StackTrace:
          {LineSeparator} 
          {exception.StackTrace}
          {IndentWith}{LineSeparator}
          {IndentWith}SerializedException:
          {IndentWith}{LineSeparator}
          {exception.ToString().IndentToDepth(IndentWith, 1)}
          {IndentWith}{LineSeparator}
          """.IndentToDepth(IndentWith, depth);



}
