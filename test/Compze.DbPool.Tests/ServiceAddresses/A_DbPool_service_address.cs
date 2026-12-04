using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Tests.ServiceAddresses;

///<summary>Where a DbPool service runs, as an application's own settings give it to a pool's registration: the host and port of its<br/>
/// registry server, written as <c>host:port</c>.</summary>
public static class A_DbPool_service_address
{
   public static class parsed_from
   {
      [XF] public static void a_machine_name_and_a_port_has_that_host_and_port() =>
         DbPoolServiceAddress.Parse("threadripper:7531").Must().Satisfy(it => it.Host == "threadripper" && it.Port == 7531);

      [XF] public static void an_IPv4_address_and_a_port_has_that_host_and_port() =>
         DbPoolServiceAddress.Parse("192.168.0.11:7532").Must().Satisfy(it => it.Host == "192.168.0.11" && it.Port == 7532);

      [XF] public static void a_bracketed_IPv6_address_and_a_port_has_that_host_and_port() =>
         DbPoolServiceAddress.Parse("[::1]:7531").Must().Satisfy(it => it.Host == "::1" && it.Port == 7531);

      [XF] public static void a_machine_name_with_no_port_is_refused_saying_how_to_write_one() =>
         Invoking(() => DbPoolServiceAddress.Parse("threadripper")).Must().Throw<ArgumentException>().Which.Message.Must().Contain("write it as host:port, such as threadripper:7531");

      [XF] public static void an_IP_address_with_no_port_is_refused() =>
         Invoking(() => DbPoolServiceAddress.Parse("192.168.0.11")).Must().Throw<ArgumentException>();

      [XF] public static void a_port_that_is_no_number_is_refused() =>
         Invoking(() => DbPoolServiceAddress.Parse("threadripper:dbpool")).Must().Throw<ArgumentException>();
   }

   public static class made_at
   {
      [XF] public static void a_port_of_0_is_refused() => Invoking(() => DbPoolServiceAddress.At("threadripper", 0)).Must().Throw<ArgumentException>();

      [XF] public static void a_port_above_65535_is_refused() => Invoking(() => DbPoolServiceAddress.At("threadripper", 65536)).Must().Throw<ArgumentException>();

      [XF] public static void an_empty_host_is_refused() => Invoking(() => DbPoolServiceAddress.At(" ", 7531)).Must().Throw<ArgumentException>();
   }

   [XF] public static void on_this_machine_is_the_loopback_address_at_port_7531() => DbPoolServiceAddress.OnThisMachine.ToString().Must().Be("127.0.0.1:7531");

   static readonly string[] AddressesAsWritten = ["threadripper:7531", "192.168.0.11:7531", "[::1]:7531"];

   [XF] public static void written_as_text_is_parsed_back_to_an_equal_address() =>
      AddressesAsWritten.Must().Satisfy(written => written.All(it => DbPoolServiceAddress.Parse(DbPoolServiceAddress.Parse(it).ToString()).Equals(DbPoolServiceAddress.Parse(it))));

   [XF] public static void with_the_same_host_in_another_case_and_the_same_port_is_equal_with_the_same_hash_code() =>
      DbPoolServiceAddress.At("THREADRIPPER", 7531).Must().Be(DbPoolServiceAddress.At("threadripper", 7531));

   [XF] public static void with_another_port_is_not_equal() => DbPoolServiceAddress.At("threadripper", 7532).Must().NotBe(DbPoolServiceAddress.At("threadripper", 7531));
}
