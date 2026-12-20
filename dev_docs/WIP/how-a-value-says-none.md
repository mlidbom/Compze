# Represent “none” as an explicit case of the value’s declared type

**Recommendation for Magnus.** Let the consumer express what absence means. A tuery for a login session can return `SessionOrNone(Session, NoSuchSession)`. The handler returns either case and the caller switches on both. Use the same type for a fact recorded in a tevent, a tessage member, a taggregate snapshot or a document. Give Compze responsibility for preserving the case and its data through either serializer. A consumer should need only its domain types and the usual type mappings.

**I would approve two framework changes and defer a public `Option<T>`.** First, make remote tueries recognize value-type results and serialize every result using its declared `TResult`. Second, support C# unions in both serializers with one explicit, type-mapped representation. A closed hierarchy is equally suitable when the cases already belong to one family. A generic option can use the same machinery if ordinary, reason-free absence later warrants a shared type. Neither framework change needs a public navigator method, result base class or serializer setting.

**What works today.** A concrete result with a property of a closed base type, whose sealed cases are mapped, works on both transports with both serializers. The two serializers also read each other’s documents of that shape. A direct union or closed-base result needs framework work. A handler returning null succeeds remotely with Newtonsoft and fails on the serving side with System.Text.Json.

## What the probes showed

Run on Windows with .NET SDK 11.0.100, runtime 11.0.0, C# 15, at Compze `1aa76c244387`. The public-client probes used `EndpointHost.Production.Create`, a best-effort endpoint and a separately built `TypermediaClient`. Each `[PCT]` ran all four pairings of serializer and transport with Microsoft DI. `[PCTSerializer]` ran both serializers. The probe inspected the actual returned case and the label on a present session wherever reading succeeded. A successful write alone would have given the wrong answer.

### Remote tuery results

Named pipes and ASP.NET Core agreed in every row. Each row covers a present login session and an absent one unless stated otherwise.

| Handler result and path | Compze.Serialization.Newtonsoft | Compze.Serialization.SystemTextJson |
|---|---|---|
| `Session?` via `Navigator.Get` | Reads `Session("Ada")` or C# null. The absent response body is the four characters `null`. | Reads `Session("Ada")`. On absence, `CompzesSystemTextJsonSerializer.Serialize(object)` calls `instance.GetType()` and throws `NullReferenceException` on the server. Client gets `TessageDispatchingFailedException`. |
| `SessionOrNone` via ordinary client discovery | `ConnectAsync` rejects the endpoint before any tuery runs. | Same rejection. |
| `SessionOrNone` sent directly to that endpoint’s address | Actual transport response contains `Value` with the case’s `$type`. Both cases read correctly. | Actual response is `{"Label":"Ada"}` or `{}`. Reading either as `SessionOrNone` throws `JsonException` because both cases accept a JSON object. |
| `Option<Session>` sent directly to the address | Both cases read correctly. `Some<Session>` has a composed generic `TypeId`. | Writes `{"Value":{"Label":"Ada"}}` or `{}`. Reading either as `Option<Session>` fails with the same ambiguity. |
| Concrete `Box<SessionOrNone>` via `Navigator.Get` | Both cases read correctly. | Discovery succeeds. Reading the property fails with the same ambiguity. |
| Closed base `Lookup` via `Navigator.Get` | Writes the concrete case without a discriminator. Read fails trying to construct `Lookup`. | Also omits the discriminator. Read fails because `Lookup` requires one. |
| Concrete `Envelope` with `Lookup Answer` via `Navigator.Get` | Both cases read correctly, with mapped `$type` on `Answer`. | Same JSON and results. |

**Discovery.** Advertising even one `Ask<SessionOrNone>` prevents this client connecting to the endpoint, including its otherwise usable handlers. `ResolvedAdvertisement` tests assignability to `IRemotableTuery<object>`. Generic covariance admits reference-type results there. A `union` declaration produces a struct. A second endpoint declaration advertising only reference-type results isolated the null and closed-hierarchy results. To observe the direct-union response, the probe sent the mapped tuery through the registered `IEndpointTransportClient.SendAsync` to the listening endpoint and used `ITypermediaSerializer.DeserializeResult<TResult>` on the returned body. This bypassed only discovery/routing. Both the handler and the transport ran. [ResolvedAdvertisement](../../src/Compze.Tessaging/_private/Transport/Advertisement/ResolvedAdvertisement.cs) · [TypermediaTransport](../../src/Compze.Tessaging/Typermedia/_private/TypermediaTransport.cs)

**Declared result type.** `TypermediaRequestHandlers` passes the result as `object` to `ITypermediaSerializer.SerializeResult`. A closed-base result therefore loses the context that would cause either writer to include its mapped discriminator. As a control, the probe gave the *same* `Found` and `Missing` values to the registered snapshot serializer with `typeof(Lookup)` as the declared type. Both writers emitted the same discriminator and both readers restored the right subclass. [TypermediaRequestHandlers](../../src/Compze.Tessaging/Typermedia/_private/TypermediaRequestHandlers.cs) · [ITypermediaSerializer](../../src/Compze.Tessaging/Typermedia/_internal/ITypermediaSerializer.cs) · [ITaggregateSnapshotSerializer](../../src/Compze.Teventive/Taggregates/_internal/ITaggregateSnapshotSerializer.cs)

**HTTP.** A separate `HttpClient` posted the same mapped tuery to `internal/rpc/tuery` with Compze’s request headers and no `Accept` header. A present result returned 200 and `text/plain; charset=utf-8` containing JSON on both. For absence, Newtonsoft returned 200 with that content type and body `null`. System.Text.Json returned 500 and `application/problem+json` naming `System.NullReferenceException`. There was no empty success response. The named-pipe client carried the serving exception in its failed response frame. [TransportRequestController](../../src/Compze.Tessaging.Transport.AspNetCore/_private/TransportRequestController.cs)

### Stored values and polymorphism

The examples below elide indentation. The plain union had a mapped class with a private setter and an empty sealed class as its cases. The probe also mapped the union and made it implement `IChoice` so it could travel behind an interface. The union member in each of the first four rows had this JSON for absence:

~~~json
{"Value":{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab02, 0"}}
~~~

That is Newtonsoft’s member value. System.Text.Json wrote `{}`. For presence, Newtonsoft put `"$type":"61757900-fd80-45c1-8c31-e33e1db5ab01, 0"` and `"Label":"Ada"` inside `Value`. System.Text.Json wrote only `{"Label":"Ada"}`.

| Where the union lived | Newtonsoft | System.Text.Json |
|---|---|---|
| Property of a `NoteCreated` tevent, committed to a SQLite tevent store, then replayed in a new container | Both cases restored on the rebuilt `Note`. | Commit succeeded for both. Replay failed at `$.Tevent.Answer`, ambiguous object. |
| Property of a `Remotable.ExactlyOnce.Tommand` | Registered tessaging serializer round-tripped both cases and preserved the case data. | Write succeeded. Read failed at `$.Answer` for both. This row exercises the serializer registration. |
| `NoteSnapshot.Answer`, memory image state store with `StoreInJsonFiles` | Commit, actual file inspection, disposal and a fresh store all agreed for both cases. | Commit wrote the file. The next store failed loading it, identifying the path and the ambiguous union. |
| `Box<SessionOrNone>` saved by `IDocumentDbUpdater.Save`, read in a new container from the SQLite document DB | Both cases restored. | Commit succeeded. Both reads failed at `$.Answer`. |
| Mapped boxed union in `Box<object>` | Writes an outer `$type` for `SessionOrNone` and an inner `$type` for its active case. Reads both. | Writes the union’s `$type` alongside the flattened case properties. The reader resolves the union, then fails to identify the case. |
| Same union in `Box<IChoice>` | Same two mapped identities. Reads both. | Fails **on write**. The mapped derived union’s converter does not support System.Text.Json polymorphism metadata. |
| `default(SessionOrNone)`, followed by the two-arm switch | Writes `{"Value":null}`, reads a union with no active case. The switch throws `SwitchExpressionException`. | Writes JSON null, reads the default union. The same switch throws. |
| Closed-base property in a concrete envelope | Writes `{"Answer":{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab08, 0"}}` for `Missing`. | Identical on both cases. Cross-reading succeeds in **both** directions. |

**Cross-reading the plain union failed in both directions.** Given Newtonsoft’s document, System.Text.Json found two possible object cases. Given System.Text.Json’s present document, Newtonsoft rejected the unknown member `Label` on `SessionOrNone`. Given the absent `{}`, Newtonsoft constructed a default union and the caller’s exhaustive switch threw. These results rule out choosing whichever serializer is convenient at each end today. [Compze’s System.Text.Json contracts](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Serialization/_private/CompzesJsonSerializerOptions.cs) · [Compze’s Newtonsoft contracts](../../src/Compze.Serialization.Newtonsoft/_private/RenamingAndNonPublicMembersSupportingJsonSettings.cs)

### What `JsonUnionAttribute` changes

.NET 11 writes the active union case directly. Its built-in reader first distinguishes JSON token kinds. `[JsonUnion]` alone left both object cases ambiguous. With `[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]`, **writing** either case failed with `NotSupportedException` because the empty `NoSuchSession` recognizes no property unique to it. As a positive control, the same attribute on `union Distinct(Session, Reason)`, with distinct properties `Label` and `Why`, round-tripped both cases in System.Text.Json. Newtonsoft continued writing its mapped `Value` format with either attribute. A property-based classifier makes a property change capable of changing case selection, and gives a Java reader no stable case identity. Rule 016 calls for one contract, free type renames and unannotated domain types. [Microsoft’s union serialization guide](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/union-types) · [JsonUnionAttribute](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.serialization.jsonunionattribute?view=net-11.0) · [Compze’s consumer serialization rule](../../.claude/rules/02-universal-compze/01-strategy/016-a-consumers-types-serialize-through-compzes-serializer.md)

### Reproducing the probes

Twenty xUnit matrix cases completed. Across them, 160 outcome observations matched the results reported here, including both cases of each value. The fixture records JSON, successful reads and exceptions for inspection. Expected failures in the tables are **observations collected inside the cases**. The full scratch fixture is included below so a change of SDK or serializer can be checked against the same inputs. Its `Session` is an application login session. All consumer types are ordinary classes except the C# union declarations. The reference-type envelope and opposite-serializer reader are controls.

<details>
<summary>Runnable scratch fixture and commands</summary>

From the Compze checkout containing this document, the following PowerShell extracts the fixture into a fresh directory under `$env:TEMP`. Project references and the linked endpoint environment come from that checkout. The runner writes observations to `observed-*.jsonl` beside its DLL and the durable data beneath the same output directory.

~~~powershell
$compze = (Get-Location).Path
$scratch = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("compze-none-" + [guid]::NewGuid().ToString("N")))
$doc = Get-Content -Raw (Join-Path $compze "dev_docs/WIP/how-a-value-says-none.md")
$files = [regex]::Matches($doc, '(?ms)^<!-- probe-file: ([\w.]+) -->\r?\n~~~[^\r\n]*\r?\n(.*?)^~~~\r?$')
foreach ($file in $files) {
    [IO.File]::WriteAllText((Join-Path $scratch $file.Groups[1].Value), $file.Groups[2].Value)
}
Push-Location $scratch
try {
    dotnet build -maxCpuCount:8 -lowPriority Probe.csproj "-p:CompzeRoot=$compze" "-p:SolutionPath=$compze/Compze.AllProjects.slnx" > build.log
    if ($LASTEXITCODE) { throw "See $scratch/build.log" }
    dotnet bin/Debug/net11.0/Probe.dll -noColor -parallel none > run.log 2>&1
    if ($LASTEXITCODE) { throw "See $scratch/run.log" }
    Get-Content run.log -Tail 2
} finally { Pop-Location }
~~~

**Probe.csproj**

<!-- probe-file: Probe.csproj -->
~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <OutputType>Exe</OutputType>
    <IsPackable>false</IsPackable>
    <!-- Compze's matrix supplies its dimensions without method parameters. -->
    <NoWarn>$(NoWarn);xUnit1006</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$(CompzeRoot)\test\Compze.Tests.Infrastructure\Compze.Tests.Infrastructure.csproj" />
    <ProjectReference Include="$(CompzeRoot)\src\Compze.Teventive.MemoryImageStateStore\Compze.Teventive.MemoryImageStateStore.csproj" />
    <ProjectReference Include="$(CompzeRoot)\src\Compze.Teventive.TeventStore\Compze.Teventive.TeventStore.csproj" />
    <PackageReference Include="xunit.v3.mtp-off" Version="4.0.3" />
    <Compile Include="$(CompzeRoot)\test\Compze.Tests.Integration\Hosting\CurrentTestsBestEffortEnvironment.cs" />
    <None Include="TestUsingPluggableComponentCombinations" CopyToOutputDirectory="Always" />
    <None Include="$(CompzeRoot)\test\test-common-appsettings.json" Link="appsettings.json" CopyToOutputDirectory="Always" />
  </ItemGroup>
</Project>
~~~

**TestUsingPluggableComponentCombinations**

<!-- probe-file: TestUsingPluggableComponentCombinations -->
~~~text
SqliteMemory:Microsoft:Newtonsoft:NamedPipes
SqliteMemory:Microsoft:Newtonsoft:AspNetCore
SqliteMemory:Microsoft:SystemTextJson:NamedPipes
SqliteMemory:Microsoft:SystemTextJson:AspNetCore
~~~

**Domain.cs**

<!-- probe-file: Domain.cs -->
~~~csharp
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Teventive.Taggregates.Tevents;
using System.Text.Json.Serialization;
using static Compze.Tessaging.TessageTypes.Remotable.NonTransactional.Tueries;
[assembly: AssemblyTypeMapper(typeof(Probe.Mapper))]
namespace Probe;

public sealed class Session(string label) { public string Label { get; private set; } = label; }
public sealed class NoSuchSession;
public interface IChoice;
public union SessionOrNone(Session, NoSuchSession) : IChoice;
[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
public union Classified(Session, NoSuchSession);
[JsonUnion] public union BareAttribute(Session, NoSuchSession);
public sealed class Reason(string reason) { public string Why { get; } = reason; }
[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
public union Distinct(Session, Reason);
public union Option<T>(None, Some<T>) where T : notnull;
public sealed class None;
public sealed class Some<T>(T value) where T : notnull
{
    public T Value { get; } = value ?? throw new ArgumentNullException(nameof(value));
}
public closed class Lookup;
public sealed class Found(Session value) : Lookup { public Session Value { get; } = value; }
public sealed class Missing : Lookup;
public sealed class Envelope(Lookup answer) { public Lookup Answer { get; } = answer; }
public sealed class Box<T>(T answer) { public T Answer { get; } = answer; }
public sealed class Change(SessionOrNone answer) : TaggregateTeventWithIdentity { public SessionOrNone Answer { get; } = answer; }
public sealed class Notice(SessionOrNone answer) : Remotable.ExactlyOnce.Tommand { public SessionOrNone Answer { get; } = answer; }
public sealed class Ask<T>(bool exists) : Tuery<T> { public bool Exists { get; } = exists; }

public class Mapper : IAssemblyTypeMapper
{
    public void Map(IAssemblyTypeMappingRegistrar map) => map
        .MapOpenGeneric(typeof(Ask<>), "61757900-fd80-45c1-8c31-e33e1db5ab00")
        .Map<Session>("61757900-fd80-45c1-8c31-e33e1db5ab01")
        .Map<NoSuchSession>("61757900-fd80-45c1-8c31-e33e1db5ab02")
        .Map<SessionOrNone>("61757900-fd80-45c1-8c31-e33e1db5ab03")
        .Map<Classified>("61757900-fd80-45c1-8c31-e33e1db5ab04")
        .Map<IChoice>("61757900-fd80-45c1-8c31-e33e1db5ab05")
        .Map<Lookup>("61757900-fd80-45c1-8c31-e33e1db5ab06")
        .Map<Found>("61757900-fd80-45c1-8c31-e33e1db5ab07")
        .Map<Missing>("61757900-fd80-45c1-8c31-e33e1db5ab08")
        .Map<Envelope>("61757900-fd80-45c1-8c31-e33e1db5ab09")
        .Map<None>("61757900-fd80-45c1-8c31-e33e1db5ab10")
        .MapOpenGeneric(typeof(Some<>),"61757900-fd80-45c1-8c31-e33e1db5ab11")
        .MapOpenGeneric(typeof(Option<>),"61757900-fd80-45c1-8c31-e33e1db5ab12")
        .MapOpenGeneric(typeof(Box<>),"61757900-fd80-45c1-8c31-e33e1db5ab15")
        .Map<Reason>("61757900-fd80-45c1-8c31-e33e1db5ab16")
        .Map<Note>("61757900-fd80-45c1-8c31-e33e1db5ab20")
        .Map<NoteCreated>("61757900-fd80-45c1-8c31-e33e1db5ab21")
        .Map<NoteTevent>("61757900-fd80-45c1-8c31-e33e1db5ab22")
        .Map<INoteCreated>("61757900-fd80-45c1-8c31-e33e1db5ab23")
        .Map<INoteTevent>("61757900-fd80-45c1-8c31-e33e1db5ab24")
        .MapOpenGeneric(typeof(NoteTevent<>),"61757900-fd80-45c1-8c31-e33e1db5ab25")
        .MapOpenGeneric(typeof(INoteTevent<>),"61757900-fd80-45c1-8c31-e33e1db5ab26")
        .Map<Change>("61757900-fd80-45c1-8c31-e33e1db5ab13")
        .Map<Notice>("61757900-fd80-45c1-8c31-e33e1db5ab14");
}
public static class Answers
{
    public static Session? Nullable(bool exists) => exists ? new Session("Ada") : null;
    public static SessionOrNone Plain(bool exists) => exists ? new Session("Ada") : new NoSuchSession();
    public static Classified Attributed(bool exists) => exists ? new Session("Ada") : new NoSuchSession();
    public static Option<Session> Optional(bool exists) => exists ? new Some<Session>(new("Ada")) : new None();
    public static Lookup Closed(bool exists) => exists ? new Found(new("Ada")) : new Missing();
    public static string Describe(SessionOrNone answer) => answer switch { Session s => s.Label, NoSuchSession => "none" };
    public static string Describe(Classified answer) => answer switch { Session s => s.Label, NoSuchSession => "none" };
    public static string Describe(Option<Session> answer) => answer switch { Some<Session> s => s.Value.Label, None => "none" };
    public static string Describe(Lookup answer) => answer switch { Found f => f.Value.Label, Missing => "none" };
}
~~~

**Note.cs**

<!-- probe-file: Note.cs -->
~~~csharp
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
namespace Probe;
public interface INoteTevent : ITaggregateTeventWithIdentity;
public interface INoteTevent<out T> : ITaggregateTevent<T> where T : INoteTevent;
public class NoteTevent<T>(T tevent) : TaggregateTevent<T>(tevent), INoteTevent<T> where T : INoteTevent;
public abstract class NoteTevent(EntityId id) : TaggregateTeventWithIdentity(id), INoteTevent;
public interface INoteCreated : INoteTevent, ITaggregateCreatedTevent { SessionOrNone Answer {get;} }
public sealed class NoteCreated(EntityId id,SessionOrNone answer) : NoteTevent(id), INoteCreated { public SessionOrNone Answer {get;} = answer; }
public sealed class NoteSnapshot(EntityId id,SessionOrNone answer) { public EntityId Id {get;} = id; public SessionOrNone Answer {get;} = answer; }
public sealed class Note : Taggregate<Note,INoteTevent,NoteTevent,INoteTevent<INoteTevent>,NoteTevent<NoteTevent>>, ISnapshotable<Note,NoteSnapshot>
{
    static readonly TeventRouting<Note,INoteTevent> Appliers = DeclareAppliers(it=>it.For<INoteCreated>(static (note,created)=>note.Answer=created.Answer));
    protected override TeventRouting TeventAppliers => Appliers;
    public SessionOrNone Answer {get; private set;}
    public static Note Create(EntityId id,SessionOrNone answer) { var note=new Note(); note.Publish(new NoteCreated(id,answer)); return note; }
    public NoteSnapshot TakeSnapshot()=>new(Id,Answer);
    public void RestoreFrom(NoteSnapshot snapshot) { RestoreIdentity(snapshot.Id); Answer=snapshot.Answer; }
}
~~~

**Probes.cs**

<!-- probe-file: Probes.cs -->
~~~csharp
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TaggregateStores;
using Compze.TypeIdentifiers.DependencyInjection;
using System.Reflection;
using System.Text.Json;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.DocumentDb;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Teventive.TeventStore.Sqlite.Wiring;
using Compze.Teventive.TeventStore.Wiring;
namespace Probe;

public class Endpoint(bool advertisesStructs) : BestEffortEndpointDeclaration<Endpoint>, IEndpointIdentity
{
    public static string Name => "NoneProbe";
    public static EndpointId Id { get; } = new(Guid.Parse("61757900-fd80-45c1-8c31-e33e1db5ab99"));
    protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<Mapper>();
    protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle)
    {
        if(advertisesStructs)
            handle.ForTuery((Ask<SessionOrNone> q) => Answers.Plain(q.Exists))
                  .ForTuery((Ask<Classified> q) => Answers.Attributed(q.Exists))
                  .ForTuery((Ask<Option<Session>> q) => Answers.Optional(q.Exists));

        handle.ForTuery((Ask<Session?> q) => Answers.Nullable(q.Exists))
              .ForTuery((Ask<Box<SessionOrNone>> q) => new Box<SessionOrNone>(Answers.Plain(q.Exists)))
              .ForTuery((Ask<Lookup> q) => Answers.Closed(q.Exists))
              .ForTuery((Ask<Envelope> q) => new Envelope(Answers.Closed(q.Exists)));
    }
}
public class Probes
{
    static void Log(string row, string label, string phase, string value)
    {
        File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "observed-" + row + ".jsonl"),
            JsonSerializer.Serialize(new {label, phase, value}) + Environment.NewLine);
    }
    static void Run(string row, string label, Func<string> action)
    {
        try { var outcome = action(); Log(row, label, "read", outcome); }
        catch(Exception ex) { Log(row, label, "exception", ex.ToString()); }
    }
    [PCT] public async Task Remote()
    {
        var row = $"{TestEnv.Serializer}-{TestEnv.Transport}";
        await using var host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.DeclaringNoTopology());
        var endpoint = host.RegisterEndpoint(new Endpoint(false));
        await host.StartAsync();
        await using var client = await CurrentTestsTypermediaClient.ConnectToAsync(endpoint.Address!, r => r.RequireMappedTypesFromAssemblyContaining<Mapper>());
        foreach (bool exists in new[] {true,false})
        {
            Run(row, $"nullable/{exists}", () => client.Navigator.Get(new Ask<Session?>(exists))?.Label ?? "null");
            Run(row, $"box/{exists}", () => Answers.Describe(client.Navigator.Get(new Ask<Box<SessionOrNone>>(exists)).Answer));
            Run(row, $"closed/{exists}", () => Answers.Describe(client.Navigator.Get(new Ask<Lookup>(exists))));
            Run(row, $"envelope/{exists}", () => Answers.Describe(client.Navigator.Get(new Ask<Envelope>(exists)).Answer));
        }
    }

    [PCT] public async Task ValueTypesOverTheWire()
    {
        var row = $"{TestEnv.Serializer}-{TestEnv.Transport}-explicit";
        await using var host = EndpointHost.Production.Create(()=>TestEnv.DIContainer.CreateTestingContainerBuilder(),CurrentTestsBestEffortEnvironment.DeclaringNoTopology());
        var endpoint = host.RegisterEndpoint(new Endpoint(true));
        await host.StartAsync();
        try { await using var client = await CurrentTestsTypermediaClient.ConnectToAsync(endpoint.Address!,r=>r.RequireMappedTypesFromAssemblyContaining<Mapper>()); Log(row,"connect","read","connected"); }
        catch(Exception ex) { Log(row,"connect","exception",ex.ToString()); }
        var assembly = typeof(Compze.Tessaging.Endpoints.Endpoint).Assembly;
        var transport = endpoint.ServiceLocator.Resolve(assembly.GetType("Compze.Tessaging._private.Transport.IEndpointTransportClient",true)!);
        var serializer = endpoint.ServiceLocator.Resolve(assembly.GetType("Compze.Tessaging.Typermedia._internal.ITypermediaSerializer",true)!);
        var req = assembly.GetType("Compze.Tessaging._internal.Transport.TransportRequest",true)!;
        var ctor = req.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==5);
        var kind = Enum.Parse(ctor.GetParameters()[0].ParameterType,"TypermediaTuery");
        var typeMap = endpoint.ServiceLocator.Resolve<Compze.TypeIdentifiers.ITypeMap>();
        if(TestEnv.Transport == Transport.AspNetCore)
        {
            using var http = new HttpClient();
            foreach(bool exists in new[]{true,false})
            {
                var tuery = new Ask<Session?>(exists);
                var body = (string)serializer.GetType().GetMethod("SerializeTessage")!.Invoke(serializer,[tuery])!;
                using var content = new StringContent(body,System.Text.Encoding.UTF8,"application/json");
                content.Headers.Add("TessageId",Guid.NewGuid().ToString());
                content.Headers.Add("PayLoadTypeId",typeMap.GetId(tuery.GetType()).CanonicalString);
                content.Headers.Add("PayloadTypeName",Uri.EscapeDataString(tuery.GetType().FullName!));
                using var response = await http.PostAsync(new Uri(endpoint.Address!.Uri,"internal/rpc/tuery"),content);
                Log(row,"http-nullable/"+exists,"http",$"{(int)response.StatusCode} {response.Content.Headers.ContentType} {await response.Content.ReadAsStringAsync()}");
            }
        }
        foreach(bool exists in new[] {true,false})
        {
            void Direct<T>(string label,Func<T,string> describe)
            {
                label += "/" + exists;
                Run(row,label,()=> {
                    var q = new Ask<T>(exists);
                    var body = serializer.GetType().GetMethod("SerializeTessage")!.Invoke(serializer,[q]);
                    var request = ctor.Invoke([kind,TessageId.New(),typeMap.GetId(q.GetType()),body,null]);
                    var task = (Task<string>)transport.GetType().GetMethod("SendAsync")!.Invoke(transport,[request,endpoint.Address!,CancellationToken.None])!;
                    var json = task.GetAwaiter().GetResult();
                    Log(row,label,"json",json);
                    var restored = (T)serializer.GetType().GetMethod("DeserializeResult")!.MakeGenericMethod(typeof(T)).Invoke(serializer,[json])!;
                    return describe(restored);
                });
            }
            Direct<SessionOrNone>("plain",Answers.Describe);
            Direct<Classified>("attr",Answers.Describe);
            Direct<Option<Session>>("option",Answers.Describe);
            Direct<Lookup>("closed",Answers.Describe);
            Direct<Session?>("nullable",s=>s?.Label ?? "null");
        }
    }

    [PCTSerializer] public void RegisteredSeams()
    {
        var serializer = PCTSerializerAttribute.Serializer;
        var row = serializer + "-seams";
        var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
        var registrar = builder.Registrar.RequireMappedTypesFromAssemblyContaining<Mapper>();
        if (serializer == Serializer.Newtonsoft)
            registrar.NewtonsoftDocumentDbSerializer().NewtonsoftTypermediaSerializer().NewtonsoftTeventStoreSerializer().NewtonsoftTessagingSerializer();
        else registrar.SystemTextJsonDocumentDbSerializer().SystemTextJsonTypermediaSerializer().SystemTextJsonTeventStoreSerializer().SystemTextJsonTessagingSerializer();
        if(serializer==Serializer.Newtonsoft) registrar.NewtonsoftTaggregateSnapshotSerializer();
        else registrar.SystemTextJsonTaggregateSnapshotSerializer();
        using var container = builder.Build();
        object Resolve(string full) => container.RootResolver.Resolve(Type.GetType(full, true)!);
        var document = Resolve("Compze.Abstractions.Serialization._internal.IDocumentDbSerializer, Compze.Abstractions");
        var typermedia = Resolve("Compze.Tessaging.Typermedia._internal.ITypermediaSerializer, Compze.Tessaging");
        var tevents = Resolve("Compze.Teventive.TeventStore.Abstractions._internal.ITeventStoreSerializer, Compze.Teventive.TeventStore.Abstractions");
        var tessaging = Resolve("Compze.Tessaging.TessageBus._internal.ITessagingSerializer, Compze.Tessaging");
        foreach(bool exists in new[] {true,false})
        {
            var value = Answers.Plain(exists);
            var snapshots = Resolve("Compze.Teventive.Taggregates._internal.ITaggregateSnapshotSerializer, Compze.Teventive");
            Run(row,"declared-closed/"+exists,()=>{
                var json = (string)snapshots.GetType().GetMethod("Serialize")!.Invoke(snapshots,[Answers.Closed(exists),typeof(Lookup)])!;
                Log(row,"declared-closed/"+exists,"json",json);
                return Answers.Describe((Lookup)snapshots.GetType().GetMethod("Deserialize")!.Invoke(snapshots,[typeof(Lookup),json])!);
            });
            void RoundTrip<T>(string label, object seam, string write, string read, T original, Func<T,string> describe)
            {
                label += "/" + exists;
                Run(row, label, () => {
                    string json = (string)seam.GetType().GetMethod(write, [original!.GetType()])!.Invoke(seam, [original])!;
                    Log(row, label, "json", json);
                    var method = seam.GetType().GetMethods().Single(m => m.Name == read && (m.IsGenericMethod || m.GetParameters().Length == 2));
                    var restored = method.IsGenericMethod ? method.MakeGenericMethod(typeof(T)).Invoke(seam,[json]) : method.Invoke(seam,[typeof(T),json]);
                    return describe((T)restored!);
                });
            }
            void Doc<T>(string label,T original,Func<T,string> describe) => RoundTrip(label,document,"Serialize","Deserialize",original,describe);
            RoundTrip("tevent",tevents,"Serialize","Deserialize",new TaggregateTevent<Change>(new Change(value)), w=>Answers.Describe(w.Tevent.Answer));
            RoundTrip("tessage",tessaging,"SerializeTessage","DeserializeTessage",new Notice(value), n=>Answers.Describe(n.Answer));
            RoundTrip("root",typermedia,"SerializeResult","DeserializeResult",value, Answers.Describe);
            Doc("doc",new Box<SessionOrNone>(value),d=>Answers.Describe(d.Answer));
            Doc("doc-attr",new Box<Classified>(Answers.Attributed(exists)),d=>Answers.Describe(d.Answer));
            Doc("doc-bare",new Box<BareAttribute>(exists ? new Session("Ada") : new NoSuchSession()),d=>d.Answer switch { Session s=>s.Label, NoSuchSession=>"none" });
            Doc("doc-distinct",new Box<Distinct>(exists ? new Session("Ada") : new Reason("gone")),d=>d.Answer switch { Session s=>s.Label, Reason r=>r.Why });
            Doc("doc-object",new Box<object>(value), d=>d.Answer.GetType()==typeof(SessionOrNone)?Answers.Describe((SessionOrNone)d.Answer):d.Answer.GetType().FullName!);
            Doc("doc-iface",new Box<IChoice>(value),d=>Answers.Describe((SessionOrNone)d.Answer));
            Doc("doc-closed",new Envelope(Answers.Closed(exists)), d=>Answers.Describe(d.Answer));
            Doc("doc-default",new Box<SessionOrNone>(default), d=>Answers.Describe(d.Answer));
        }
    }
    [PCTSerializer] public void ReadOtherWritersDocuments()
    {
        IDependencyInjectionContainer Open(Serializer serializer)
        {
            var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
            var register = builder.Registrar.RequireMappedTypesFromAssemblyContaining<Mapper>();
            if(serializer == Serializer.Newtonsoft) register.NewtonsoftDocumentDbSerializer();
            else register.SystemTextJsonDocumentDbSerializer();
            return builder.Build();
        }
        var from = PCTSerializerAttribute.Serializer;
        using var writer = Open(from);
        using var reader = Open(from==Serializer.Newtonsoft ? Serializer.SystemTextJson : Serializer.Newtonsoft);
        var seam = Type.GetType("Compze.Abstractions.Serialization._internal.IDocumentDbSerializer, Compze.Abstractions",true)!;
        var write = writer.RootResolver.Resolve(seam);
        var read = reader.RootResolver.Resolve(seam);
        foreach (bool exists in new[]{true,false})
        {
            void Exchange<T>(string label,T document,Func<T,string> describe)
            {
                Run(from+"-cross",label+"/"+exists,()=>{
                    var json=(string)write.GetType().GetMethod("Serialize",[typeof(T)])!.Invoke(write,[document])!;
                    var restored=(T)read.GetType().GetMethod("Deserialize",[typeof(Type),typeof(string)])!.Invoke(read,[typeof(T),json])!;
                    return describe(restored);
                });
            }
            Exchange("plain",new Box<SessionOrNone>(Answers.Plain(exists)),d=>Answers.Describe(d.Answer));
            Exchange("closed-envelope",new Envelope(Answers.Closed(exists)),d=>Answers.Describe(d.Answer));
        }
    }

    [PCT] public void SqliteStorage()
    {
        var row = $"{TestEnv.Serializer}-{TestEnv.Transport}-sqlite";
        foreach(bool exists in new[] {true,false})
        {
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"sqlite",Guid.NewGuid().ToString("N")));
            var db = new FileInfo(Path.Combine(folder.FullName,"notes.sqlite"));
            IDependencyInjectionContainer Open()
            {
                var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
                builder.Registrar.RequireMappedTypesFromAssemblyContaining<Mapper>().CurrentTestsSerializersIfNotClonedContainer()
                    .SqliteDomainDatabase(db).SqliteDocumentDbSqlLayer().DocumentDb()
                    .SqliteTeventStoreSqlLayer().TeventStore(store=>store.Taggregate<Note>()).LocalTessagingEngine(_=>{});
                return builder.Build();
            }
            Run(row,"document/"+exists,()=>{
                using(var writer=Open()) writer.ScopeFactory.ExecuteUnitOfWork(unit=>unit.Resolve<IDocumentDbUpdater>().Save("answer",new Box<SessionOrNone>(Answers.Plain(exists))));
                Log(row,"document/"+exists,"commit","ok");
                using var reader=Open();
                return reader.ScopeFactory.ExecuteInIsolatedScope(scope=>Answers.Describe(scope.Resolve<IDocumentDbReader>().Get<Box<SessionOrNone>>("answer").Answer));
            });
            Run(row,"tevent/"+exists,()=>{
                var id = EntityId.New();
                using(var writer=Open()) writer.ScopeFactory.ExecuteUnitOfWork(unit=>unit.Resolve<ITaggregateStoreUpdater>().Add(Note.Create(id,Answers.Plain(exists))));
                Log(row,"tevent/"+exists,"commit","ok");
                using var reader=Open();
                return reader.ScopeFactory.ExecuteInIsolatedScope(scope=>Answers.Describe(scope.Resolve<ITaggregateStoreReader>().Get<Note>(id).Answer));
            });
        }
    }

    [PCT] public void Store()
    {
        var row = $"{TestEnv.Serializer}-{TestEnv.Transport}-store";
        foreach(bool exists in new[] {true,false})
        {
            var label = "snapshot/" + exists;
            var folder = new DirectoryInfo(Path.Combine(AppContext.BaseDirectory,"snapshots", Guid.NewGuid().ToString("N")));
            var id = EntityId.New();
            IDependencyInjectionContainer Open()
            {
                var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
                builder.Registrar.RequireMappedTypesFromAssemblyContaining<Mapper>()
                    .CurrentTestsSerializersIfNotClonedContainer()
                    .MemoryImageStateStore(store=>store.Taggregate(()=>new Note()).StoreInJsonFiles(folder, files=>files.UseFolder<Note>("notes")));
                builder.Registrar.LocalTessagingEngine(_=>{});
                return builder.Build();
            }
            Run(row,label,()=> {
                using(var writer = Open())
                    writer.ScopeFactory.ExecuteUnitOfWork(unit => unit.Resolve<ITaggregateStoreUpdater>().Add(Note.Create(id,Answers.Plain(exists))));
                var path = Directory.GetFiles(folder.FullName,"*.json",SearchOption.AllDirectories).Single(p=>p.EndsWith(id.Value+".json"));
                Log(row,label,"json",File.ReadAllText(path));
                using var reader = Open();
                return Answers.Describe(reader.RootResolver.Resolve<ITaggregateStoreReader>().Get<Note>(id).Answer);
            });
        }
    }
}
~~~

</details>

## The choices in consumer code

The examples use the fixture’s `Ask<TResult> : Remotable.NonTransactional.Tueries.Tuery<TResult>`. `Exists` stands in for a lookup. Each handler is registered as `handle.ForTuery((Ask<TResult> q) => Answer(q))` with its concrete result type. Each caller uses `Navigator.Get` and a switch expression without a catch-all. C# reports newly uncovered cases when a union or closed hierarchy changes and the caller recompiles. The caller still needs a wire representation its version understands. [C# union types](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union) · [C# closed hierarchies](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/closed)

### A. `T?` and null

~~~csharp
static Session? Answer(Ask<Session?> q) => q.Exists ? new Session("Ada") : null;

var text = client.Navigator.Get(new Ask<Session?>(exists)) switch
{
    Session session => session.Label,
    null => "No such session"
};
~~~

This costs one annotation and no Compze public types. A nullable reference annotation helps flow analysis, but `Session` and `Session?` have the same runtime `Type`. `Nullable<T>` for value types is different, and boxing a nullable value without a value produces null too. Neither representation explains *why* something is absent. A caller can use `!` and pass a null result into a non-nullable contract.

To support this choice, both writers would need to emit the JSON token `null` for an absent result, both readers would need to accept it, and named pipes and HTTP would return an ordinary success. A Java reader can read that token without a type map. Present polymorphic values still require a declared type and their usual mappings. Tevents, tessages, snapshots and documents would also need a contract distinguishing an explicitly null member from one omitted during schema evolution. Honouring an intentional omission is especially relevant to JAStudio. Retaining `T?` would minimize consumer edits. I would decline this as Compze’s convention for optional values.

### B. Compze ships `Option<T>`

~~~csharp
public sealed class None;

public sealed class Some<T>(T value) where T : notnull
{
    public T Value { get; } = value ?? throw new ArgumentNullException(nameof(value));
}

public union Option<T>(None, Some<T>) where T : notnull;

static Option<Session> Answer(Ask<Option<Session>> q) =>
    q.Exists ? new Some<Session>(new Session("Ada")) : new None();

var text = client.Navigator.Get(new Ask<Option<Session>>(exists)) switch
{
    Some<Session> some => some.Value.Label,
    None => "No such session"
};
~~~

This gives every consumer the same binary result, also usable for `Option<Guid>` in a snapshot or `Option<string>` in a tevent. .NET 11 has the union machinery and no BCL `Option<T>`. Microsoft’s documented option is a user declaration. Disjoint `Some<T>` and `None` work even when `T` itself is `None` or an interface. The enclosing case adds a level for the caller and on the wire. Distinct reasons for absence still need domain cases. [C# union declarations](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union#union-declarations)

The minimum public surface shown is three types and `Some<T>.Value`, plus their constructors and compiler-generated union members. Compze would own their mappings, contract and documentation for every consumer. `MapOpenGeneric` for `Some<>` and `Option<>` plus a leaf mapping for `None` suffice on the framework side. A consumer maps its type arguments where required. The probe’s `Some<Session>` discriminator was `61757900-fd80-45c1-8c31-e33e1db5ab11[[61757900-fd80-45c1-8c31-e33e1db5ab01, 0]], 0`. Java can treat a declared constructed type’s identity as an opaque contract identifier. [IAssemblyTypeMappingRegistrar](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/main/src/Compze.TypeIdentifiers/IAssemblyTypeMappingRegistrar.cs)

The native-union routing and serializer changes below apply to this option as well. A `where T : notnull` constraint gives compile-time warnings, while the constructor rejects a runtime null. `default(Option<T>)` still has no active case. Neither a default union nor `Some(null)` should serialize as `None`. A consumer-local `Option<T>` has the same behavior and needs its own mappings. A shared type would earn its place if independent consumers need to *exchange* the same unqualified absence, or if its reuse is worth those permanent types.

### C. The consumer declares the cases

~~~csharp
public sealed class NoSuchSession;
public union SessionOrNone(Session, NoSuchSession);

static SessionOrNone Answer(Ask<SessionOrNone> q) =>
    q.Exists ? new Session("Ada") : new NoSuchSession();

var text = client.Navigator.Get(new Ask<SessionOrNone>(exists)) switch
{
    Session session => session.Label,
    NoSuchSession => "No such session"
};
~~~

This is my first choice when an existing success type already expresses the positive result. `Session` needs no new base class or wrapping `Some`. The absence case can acquire meaningful data, or the consumer can add a distinct case once callers need to distinguish it. The same declaration works as a typed member or collection element wherever Compze sends or stores it. A binary optional with no reason can use a consumer’s reusable `None`. The tradeoff is that two consumers’ independently declared cases are different contracts. They must share a contract and mappings when they communicate.

Compze adds support for the C# language feature internally. Consumer case types get stable `TypeId` mappings. The union needs an identity wherever a more general declaration erases it, or where it is part of another mapped type’s identity. Neither a JSON attribute nor a serialization callback belongs on `SessionOrNone`. Its non-nullable case annotations help callers. A real case object is required at runtime, including for the empty case.

### D. The consumer declares a closed hierarchy

~~~csharp
public closed class Lookup;
public sealed class Found(Session value) : Lookup { public Session Value { get; } = value; }
public sealed class Missing : Lookup;

static Lookup Answer(Ask<Lookup> q) =>
    q.Exists ? new Found(new Session("Ada")) : new Missing();

var text = client.Navigator.Get(new Ask<Lookup>(exists)) switch
{
    Found found => found.Value.Label,
    Missing => "No such session"
};
~~~

Choose this for outcomes that form a family in the domain or have behavior of their own. Its cases must derive from the base in the same assembly. An existing sealed success type needs a wrapper such as `Found`. The base is a reference type, so the existing discovery check accepts the tuery. Nullable reference types help detect an accidental null, but a handler can still produce one. The result writer should reject it. Compze adds no public types.

For a declared `Lookup`, both serializers already know the same representation for mapped subclasses. `Missing` is an object containing only its mapped `$type`. `Found` adds its `Value`. The declared-result fix would bring that format to a root result. Typed members of tevents, tessages, snapshots and documents can use the existing polymorphic contracts. The wire cases can map directly to Java implementations of a sealed interface. Using CLR subclass names as discriminators would forfeit free renames.

**A usable form today.** Put the closed-base member in an ordinary concrete result. The fixture ran this exact arrangement:

~~~csharp
public sealed class Envelope(Lookup answer) { public Lookup Answer { get; } = answer; }

static Envelope Answer(Ask<Envelope> q) =>
    new(q.Exists ? new Found(new Session("Ada")) : new Missing());

var text = client.Navigator.Get(new Ask<Envelope>(exists)).Answer switch
{
    Found found => found.Value.Label,
    Missing => "No such session"
};
~~~

This adds a containing type, property and JSON level. It already satisfies ordinary client discovery, serializer interchange and a reasoned absence. It is an appropriate final design when the containing result carries other information. For a result containing exactly one value it spends a consumer type to supply the declared-type context Compze already knows.

### Proposed contract for the two framework changes

1. **Preserve the declared result type to the point of writing.** Recognize an implementation of the open generic `IRemotableTuery<>` regardless of its result’s value/reference category. Obtain the result type from the registered tuery contract and carry it to `ITypermediaSerializer.SerializeResult`. The server already knows the tuery it dispatched. No response-type header is necessary. A typermedia tommand with a result uses this seam too. A void tommand has no result to validate. Check other uses of `ITuery<object>` in tessage validation for the same covariance assumption. The existing snapshot serializer’s declared-type overload demonstrates the write behavior for polymorphic roots.
2. **Give native unions one small, unambiguous JSON contract.** My proposed first format is a union envelope with two reserved members, `$type` and `$value`. `$type` is the active value’s canonical `TypeId`. `$value` is the active value serialized through Compze using its concrete contract. The reader resolves `$type` through `ITypeMap`, checks that the resolved type belongs to a case of the declared union, deserializes the payload and constructs that union. A rename preserves its mapping. A changed property still follows the domain type’s normal serialization rules. Both packages implement this in their common contract machinery for all their feature registrations. On System.Text.Json the converter for a mapped union behind an interface or object must cooperate with the outer polymorphic writer as well. A classifier on the inner union alone cannot repair the observed interface write failure.

Proposed JSON for the two cases of `SessionOrNone`, using the actual probe mappings:

~~~json
{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab01, 0","$value":{"Label":"Ada"}}
~~~

~~~json
{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab02, 0","$value":{}}
~~~

An erased union needs **two identities**. A member declared `object` or `IChoice` first identifies the union it holds. The payload then identifies the case. Otherwise deserialization can return a `NoSuchSession` where the application stored a boxed `SessionOrNone`. For that position the absence above would be:

~~~json
{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab03, 0","$value":{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab02, 0","$value":{}}}
~~~

This contract costs `"$value":{}` for a marker. A flattened case object is shorter and is a reasonable alternative for class-only unions. A uniform envelope gives strings, numbers, arrays, nested unions and object cases the same framing, including an object with its own polymorphic metadata. It also avoids binding the protocol to the compiler-generated `Value` property. For an ordinary closed-base property the existing, smaller inline `$type` representation already works. The proposed union examples are design vectors. The probes above measured the current formats.

For a union of unrelated concrete types, the runtime value identifies exactly one construction path. For a polymorphic case, require that the concrete type is mapped and accepted by a declared case. Where multiple cases accept the same runtime type, a C# declared union stores only its contents. A writer cannot recover which constructor the caller used. I would support an exact case or a unique most-specific assignable case first and reject ambiguous overlapping contracts on both ends. Two different domain meanings for the same payload type can always use two nominal case classes. [C# union conversion and matching](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union)

**Sender and storage boundary.** Reject a null result of a result-bearing handler with the tuery and its declared result type in the error. Reject an uninitialized union, null active value, unknown mapping or inadmissible case wherever the union writer encounters one, before acknowledging a result or committing invalid bytes. Include the member path for nested failures. A reader must also reject a missing required union, a malformed envelope, an unknown case, or a payload inconsistent with its discriminator. `None` is a real case and an unknown future case is a contract mismatch. A mixed-version Java or .NET reader must preserve that distinction. On the local execution path, apply the same null-result rule if local and remote tueries are to promise the same result contract.

**Scope of null checking.** I would enforce that invariant on result-bearing operations and on all values declared as unions. I would express intentional absence in newly designed stored and sent domain contracts as a case. Silently rewriting arbitrary nullable properties, collection entries or omitted JSON members to a case would discard information the consumer owns. A global prohibition on null anywhere in any consumer object graph is a separate, more invasive decision. Nullable reference annotations are not a reliable runtime discriminator for that policy. An old consumer document missing a newly required union member needs an explicit domain default or an import decision.

**HTTP and Java.** A completed tuery with no matching item is a successful Compze RPC with a typed case in its body. A gateway exposing a resource-oriented HTTP API can map `NoSuchSession` to 404 on an individual route. `204` removes the case and its possible data. A future Java sidecar can map the declared contract and canonical case identifiers to Java classes, parse the same envelopes from HTTP and from stored JSON, and reject unknown cases explicitly. A handler returning an absence case completed its task. Cancellation, a lost reply and a failure decoding a received result retain their own outcomes. Java must compare generic identifiers in full and recognize the contract’s stable BCL identifiers when used as arguments. An interoperable client needs the request route, headers, response media type and error contract too. A change to announce successful JSON as `application/json` would be a separate HTTP decision. No Java client was exercised.

**Effect on existing consumers.** Cloyt’s `PageOfThePipeline : Tuery<PipelinePageAnswer?>` describes a specific absence when the requested page does not exist. Under A it retains its contract and requires consistent null handling. Under B it returns `Some<PipelinePageAnswer>` or `None`. Under C it can return `PipelinePageAnswer` or `NoSuchPipelinePage`. Under D it returns a found/missing subtype. Each explicit form replaces the handler’s null and the caller’s null branch with named cases and registers the types that cross the boundary. The variant with a containing result works today if it is worth changing before Compze does.

JAStudio already stores `SentenceDto` as a `SentenceNote` snapshot. `ParsingResult` is nullable. `ParsingCase` is nullable and explicitly omitted when null. `BreakdownWordDto.VocabId` is a nullable value type. A can preserve those field conventions. B would introduce shared `Option<T>` fields, C could distinguish such domain states as an unparsed sentence, and D could put the mapped derived value directly into a typed property. JAStudio would decide field by field whether absence is meaningful, whether a natural domain default suffices, and what its existing corpus files mean. Replacing an omitted field with an explicit case changes the human-edited JSON and may require updating its DTO-to-domain conversion and rebuildable MemoryPack cache. Compze’s greenfield status permits the best contract, while JAStudio still owns any import or rewrite of its own data. [Compze’s snapshot design](consumer-types-serialize-through-compzes-serializer.md) · [Current serializer differences](system-text-json-spike.md)

## Open questions for Magnus

1. **Does plain absence deserve one public Compze type family now?** I would start with consumer-owned cases. The evidence that would change my answer is consumers needing the same binary optional contract across boundaries where neither owns the other’s types. A future BCL option would reduce the value of shipping our own.
2. **How much does compact, human-edited JSON matter for unions?** I favor the uniform envelope. If the empty case occurs in thousands of corpus entries, a mapped marker object containing just `$type` is worth weighing against a second encoding for non-object or erased cases. There is no measurement here of the size or editing impact on a real corpus.
3. **Should absence always be explicit in persisted contracts, even where an omitted member has an established domain meaning?** I would require an explicit case for union slots and root results, leave decisions about other members with their owner, and make any stronger policy a deliberate choice.

Before publishing native-union support, I would require proof of cross-reading for the two proposed JSON vectors, an erased union, a primitive case, constructed generics and a renamed case retaining its `TypeId`. Include mixed old/new readers, missing members, `default`, overlapping cases and rejection before a durable commit. The scratch fixture establishes the current failures and the closed-hierarchy alternative. It does not implement the proposed codec or establish the cost of that codec.
