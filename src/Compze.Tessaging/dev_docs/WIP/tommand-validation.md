# Tommand validation: declared rules, the serving endpoint's rules, and a refusal a caller can use

> A proposal for discussion with Magnus, written 2026-12-14. Nothing here is implemented, and only what "Decided" lists
> is decided. Every sname in it is provisional. Its topics:
>
> - `3654ee6bfc8c4aa38dca97431ec958ca`, "Tommand validation today: the inventory", which it follows from.
> - `83b320946654409c9bee6ecc196b1bf0`, "Designing tommand validation at the serving endpoint", where it is discussed.
> - `82fbb5c005774bf08c71bba225737777`, "Should the serving endpoint check a tommand's declared rules again?".
> - `d12da3782cbb45c0ae38ac2fd55bbb37`, "Which validation library declares a tommand's rules, and are the guards pluggable?",
>   decided.
> - `767ba5fd94e8418fa6767f6ca43caf91`, "A type that checks itself in its constructor can be read around the check", a
>   finding about the serializer, withdrawn: it happens only on version skew, which is the application's to handle.
> - `b6591e436dfa4c7bb9f733808ec6a4e3`, "The inbox retries a tessage it can't deserialize, for five minutes", a finding
>   about the inbox. Magnus agreed to mark such a tessage failed at its first try, and compze-owner-rep has it to place.
>
> Magnus reads the topics, not this document: whatever he must know or answer is said there. This is the working record.

**A tommand's serving endpoint gets rules of its own, registered beside the tommand's handler. Compze runs them in two
places: when a caller asks whether the endpoint would accept a tommand, executing nothing, and at every post, before the
handler. Both answer the same way: the rules the tommand breaks, each with a message and the members it concerns.** The
rules a tommand declares itself, with DataAnnotations, stay the standard library's: a UI checks them before it posts, and
Compze only guards against a caller that didn't.

## What a caller can find out today

| Question | Answer today |
|---|---|
| Does this tommand break a rule it declares itself? | Whoever holds it runs DataAnnotations' `Validator`, or their UI framework does. |
| I posted one that does. | The navigator throws an internal exception with the broken rules as text, before sending. |
| Would the serving endpoint accept this tommand? | Nobody can ask. |
| I posted one it doesn't accept. | The handler throws, and the caller gets `TessageHandlerFailedException`, whose message holds the exception's type and stack trace as text. Or the handler returns a result type the tapi invented for the purpose. |

The first two stay as they are: see "2. The declared rules stay the standard library's". The serving endpoint never
checks the declared rules: it deserializes the tommand and runs the handler.

## What consumers built for lack of it

- **The AccountManagement sample** makes "Email is already registered" a value of the tommand's result:
  `RegistrationAttemptResult` with a `RegistrationAttemptStatus`. `RegisterController` maps it to the `Email` field by hand.
  A wrong old password in `ChangePassword` is a `WrongPasswordException` in the handler, which reaches the caller as text.
- **Cloyt** has two types of its own in its tapi:
  - `RefusalAnswer(Error, Reason)`: why the hub refused, for a human and as a word a program tells apart, carried in a
    tommand's result.
  - `TommandOffered(WhyUnavailable)`: a resource says, for each tommand it offers, whether it can be posted now and why
    not. It has a `todo:compze:` asking Compze to carry offered tommands this way.
  
  Its handlers also throw, as `RefusedByThePieceOfWorkException`, and its specifications then expect
  `TessageHandlerFailedException`.

So consumers need to hear three things from the serving endpoint, and each built its own way to say them:

1. Whether a tommand can be posted at all, before anyone fills it in.
2. Whether a filled-in tommand would be accepted, before it is posted.
3. That a posted tommand was refused, with nothing done, and why.

This proposal standardizes the second and the third. The first is in "What this leaves out".

## Vocabulary

- **Declared rule:** a rule the tommand's type declares with DataAnnotations: an attribute on a property, or
  `IValidatableObject`. It needs nothing but the tommand, so anyone who holds the tommand can check it.
- **The serving endpoint's rule:** a rule only the endpoint that serves the tommand can check, because it needs the
  endpoint's state: "the email is not registered yet".
- **Validator:** the function a serving endpoint registers for a tommand type, which checks that endpoint's rules.
- **Broken rule:** a rule that a tommand breaks, told as a message for a human and the snames of the members it concerns.
  Not "failure", which in Tessaging is a handler's: here no handler ran.
- **Validating:** asking the serving endpoint which of its rules a tommand breaks, without executing it.
- **Refusing:** the serving endpoint not running a posted tommand's handler, because the tommand breaks one of its rules.

## The design

### 1. A broken rule is a type of Compze's own

```csharp
public sealed class BrokenRule
{
   public string Message { get; }
   public IReadOnlyList<string> Members { get; } //None when the rule concerns the tommand as a whole.
}
```

Validators return them, validating answers them, and a refused post carries them. The alternative is DataAnnotations'
`ValidationResult`, which has the same two members:

| | `ValidationResult` | Compze's own type |
|---|---|---|
| Compze's public API | Tied to DataAnnotations for good, by the validators' return type and the refusal's property. | Names no validation library. Which one checks the declared rules can change, or become pluggable, and no consumer breaks. |
| A UI showing it | Converts it. MVC's `ModelState.AddModelError` and Blazor's `ValidationMessageStore.Add` take a member and a message, not a `ValidationResult`. | Converts it, the same way. |
| Made to travel | No. `ValidationResult.Success` is null, and its message is nullable and settable. | Yes. Immutable, and never without a message. |
| Room to grow | None, such as for the word a program tells apart, which Cloyt's `RefusalAnswer` has. | Compze adds a member. |
| Code that already produces `ValidationResult`s | Used in a validator as it is. | Converted in one line. |
| Types to learn | None new. | One, of two members. |

I first recommended `ValidationResult`, on the assumption that UI frameworks take them in. They don't: each makes them
itself from the declared rules, and takes what comes from elsewhere as a member and a message.

### 2. The declared rules stay the standard library's

A UI checks a tommand's declared rules before it posts, with `System.ComponentModel.DataAnnotations.Validator`, or its UI
framework does: MVC's model binding and Blazor's `DataAnnotationsValidator` both do. Compze adds nothing to that, and
makes no check of its own public. The navigator's guard runs the standard call, and nothing else:

```csharp
Validator.TryValidateObject(tommand, new ValidationContext(tommand), brokenRules, validateAllProperties: true);
```

- **The guard stays what it is:** it throws at a caller that posts a tommand that breaks a declared rule. That is a bug
  in the caller, so its exception stays internal: nobody catches it.
- **A UI that checks less than the guard hears it at the first such post.** The usual slip is to leave out
  `validateAllProperties: true`: of the attributes on properties, only `[Required]` is then checked.
- **It doesn't look inside a tommand's nested objects.** A rule on a member of a value the tommand holds is checked only
  when the tommand's `IValidatableObject` does it.

#### Why DataAnnotations, compared afresh on 2026-12-14

- **Microsoft builds on it again.**
  - .NET 11 added asynchronous rules to it, in the base class library: `AsyncValidationAttribute`,
    `IAsyncValidatableObject` and `Validator.TryValidateObjectAsync`.
    [What's new in .NET libraries for .NET 11](https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/libraries)
  - Microsoft.Extensions.Validation, new in .NET 10, validates nested objects and collections and localizes messages,
    from the same attributes. Blazor forms and Minimal APIs use it, and .NET 11 no longer marks it experimental.
    [Validation in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/validation?view=aspnetcore-11.0)
- **It is the only format any .NET UI framework reads by itself:** MVC, Razor Pages and Blazor do.
- **It is in the base class library,** so a tapi needs no package for it.
- **FluentValidation is the one widely used alternative,** at 12.2.0 since October 2026. Its own documentation says:
  - It has no integration with Blazor: third parties offer some.
    [Blazor](https://docs.fluentvalidation.net/en/latest/blazor.html)
  - Its automatic validation in MVC is "no longer recommended", and its ASP.NET package "no longer supported".
  - It is "a server-side library and does not provide any client-side validation directly".
    [ASP.NET Core](https://docs.fluentvalidation.net/en/latest/aspnet.html)
  
  Its strength is rules that are conditional, composed or need services. In this design, those that need services are
  the serving endpoint's, and a validator may run FluentValidation inside itself.
- **Avalonia 12, which Cloyt, JAStudio and Deskmancer use, reads neither by itself.** Its DataAnnotations plugin is off
  unless the application turns it on, and it prefers that a view model tells its errors through `INotifyDataErrorInfo`.
  CommunityToolkit.Mvvm, which all three have, does that from DataAnnotations, with `ObservableValidator`.
  [Data validation](https://github.com/avaloniaui/avalonia-docs/blob/main/docs/app-development/data-validation.md)
  None of the three uses DataAnnotations or `INotifyDataErrorInfo` today.
- **Any library can still do a tommand's checking:** the tommand implements `IValidatableObject`, and calls it there.

#### The guards are not pluggable

A plug would be an interface that each endpoint and client registers implementations of, for the guards to ask.

- **Which rules a tommand has would then depend on what each process registered,** not on the tommand's type alone. A
  client and its serving endpoint could disagree, and a process that registered nothing would guard nothing.
- **`IValidatableObject` is already the plug,** at the tommand, where both sides get the same rules by construction.
- **It can be added later, and nothing breaks,** as long as no DataAnnotations type is in Compze's public API. With a
  broken rule as Compze's own type, none is: the guard's exception is internal.

#### An asynchronous rule is not a declared rule

Microsoft's own example of .NET 11's asynchronous rules is `[UniqueEmail]`, which asks a service whether an email is
registered: a serving endpoint's rule, written as an attribute. On a tommand it meets the guards, which are synchronous:

- **Today's guard throws on such a tommand, at every post.** An asynchronous-only attribute throws from its synchronous
  `IsValid`, as Microsoft's guidance says to, and `Validator.TryValidateObject` calls it. Verified on .NET 11.0.1.
- **The serving endpoint's rules are validators, not asynchronous attributes,** because:
  - The attribute sits on the tommand, in the tapi. The service it asks must then be an interface of the tapi,
    implemented at the serving endpoint, and once more in every process that should run the rule.
  - Where the service is missing, Microsoft's example of `IAsyncValidatableObject` skips the rule, silently.
  - Microsoft.Extensions.Validation runs asynchronous rules in parallel, which a unit of work's transaction isn't for.
  - A validator is domain code beside the handler, with its dependencies as parameters, as a handler has.

So a tommand type with an asynchronous rule is a mistake that Compze should name when the type is registered, not at its
first post, which is decided.

### 3. The serving endpoint's rules: a validator beside the handler

A tommand's type says, in the tapi, that its serving endpoint has rules for it:

```csharp
public class OpenAccount(string email) : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<AccountResource>,
                                         IValidatedByItsServingEndpoint
{
   [Required] [Email] public string Email { get; private set; } = email;
}
```

The serving endpoint registers the validator in an override of its own, as it registers handlers:

```csharp
protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
   .ForTommand((OpenAccount tommand, Accounts accounts) => accounts.Open(tommand.Email));

protected override void RegisterTommandValidators(ITommandValidatorRegistrar validate) => validate
   .ForTommand((OpenAccount tommand, Accounts accounts) => accounts.WhyItCannotOpen(tommand.Email));
```

- **A validator is a read, as a tuery's handler is:** it takes the tommand and its dependencies, resolved from an
  `IScopeResolver`, and returns the rules the tommand breaks. It changes nothing. It has a synchronous and an
  asynchronous form.
- **It gets only tommands that pass their declared rules.** Compze checks those first, at the serving endpoint too, so a
  validator can call `Email.Parse(tommand.Email)` without a thought.
- **The endpoint refuses to start** when it handles a tommand type that says `IValidatedByItsServingEndpoint` and has no
  validator for it, or has a validator for a type that doesn't say so.

### 4. Validating: a third verb, beside getting and posting

```csharp
IReadOnlyCollection<BrokenRule> brokenRules = await navigator.ValidateAsync(tommand, cancellationToken);
```

- **It asks only what the standard library can't answer:** whether the serving endpoint's rules accept the tommand. It
  takes only a tommand whose type says `IValidatedByItsServingEndpoint`, so asking about any other doesn't compile.
- **The tommand goes to the endpoint that serves it,** routed as a post of it would be. The endpoint runs the validator in
  a scope of its own with no transaction, as a tuery, and answers the broken rules. No handler runs.
- **The guard applies as at a post:** a tommand that breaks a declared rule throws at the caller, before anything is sent.
  So a UI asks once its own check of the declared rules passes.

On the wire it is a new kind of request that carries the tommand, not a tuery type of its own. So it needs no type
mapping, and it can't be routed anywhere but where the tommand is served.

### 5. Posting: the same rules, before the handler

The serving endpoint, on every post:

1. Checks the declared rules, unless open decision 3 drops it.
2. Runs the validator: for an at-most-once tommand inside its unit of work, so that the validator and the handler read in
   one transaction.
3. Runs the handler, only if the tommand broke no rule.

The two steps find different things, which reach the caller differently:

- **A broken declared rule is a bug in the caller,** which got past its guard: a client built against an older tapi
  assembly, or a property that didn't survive serialization. The endpoint refuses the tommand as it refuses one it can't
  deserialize today: the caller gets `TessageNotExecutedException`, with the broken rules as text.
- **A broken rule of the serving endpoint's is a refusal,** which a correct caller can meet, and shows its user:

```csharp
try { account = await navigator.PostAsync(tommand, cancellationToken); }
catch(TommandRefusedException refused) { Show(refused.BrokenRules); }
```

`TommandRefusedException` is a `TessageNotExecutedException`: its handler never ran, which is what that type says. It is
the one public exception this design adds.

A caller that validated first can still be refused: someone else registered the email in between. That is rare, and it
is why the check at the post can't be left out.

### 6. In one process

A strictly-local tommand's validator is registered the same way, and `ILocalTypermediaNavigatorSession` and
`IIndependentLocalTypermediaNavigator` get the same `Validate`. `Execute` runs the validator before the handler and throws
the same exception.

### 7. What the sample becomes

- `Register` returns the `AccountResource`. `RegistrationAttemptResult` and `RegistrationAttemptStatus` go away.
- Its validator answers "Email is already registered" for `Email`. `Account.Register` asserts that the email is free,
  where it returns a status today.
- `ChangePassword`'s validator answers "Wrong password" for `OldPassword`, where the handler throws
  `WrongPasswordException` today.
- `RegisterController` adds the serving endpoint's broken rules to `ModelState` with one loop, beside those MVC found
  itself.
- `LogIn` keeps its result. A failed login is no refusal: it happened, and the account records it, as
  `IAccountTevent.LoginFailed`. That is the line between the two: a refusal does nothing.

## What this leaves out

- **Exactly-once tommands.** Nobody waits for their answer, so there is nobody to tell, and they are valid by
  construction: see "Decided". Their sender's guard stays as it is, and the inbox gets no check of declared rules.
- **Whether a tommand can be posted at all, before it is filled in:** Cloyt's `TommandOffered`. It asks about the state of
  what the tommand acts on, and the resource that hands the tommand out answers it. A validator can't: it gets only
  tommands that pass their declared rules, and a tommand nobody has filled in doesn't. A resource member type for it could
  come later, and its handler could then share the domain's method with the validator.
- **A broken rule a program can tell apart,** as the `Reason` of Cloyt's `RefusalAnswer`. A type of Compze's own can get
  it when a consumer needs it.
- **Messages in the caller's language.** A validator's messages are made at the serving endpoint, in its culture.
- **A step that validates, in a `NavigationSpecification`.**
- **A pipeline that consumers add steps to.** The todo in `RemotableTypermediaNavigator` asks for one, for "tommand
  validation, caching layers etc.". Validation needs two fixed steps, one in the navigator and one before the handler,
  and no consumer has asked to add a step of their own.

## Decided

By Magnus, 2026-12-14.

On topic `3654ee6bfc8c4aa38dca97431ec958ca`, "Tommand validation today: the inventory":

- **Compze is no middleman to the standard validation library.** It makes no check of the declared rules public: "I
  don't see why compze should be acting middle man to the standard validation library".
- **The navigator's check is a guard,** not something a UI uses: "The UI should check for that type of validation error
  before sending. The navigator just guards against a UI that messed up and throws if it did."

On topic `83b320946654409c9bee6ecc196b1bf0`, "Designing tommand validation at the serving endpoint":

- **A validator gets only tommands that pass their declared rules.** So nobody can write a validator that breaks on
  malformed input. The price: a UI asks the serving endpoint only once the whole form passes its declared rules, so
  "Email is already registered" shows only once the password is valid too.

On topic `82fbb5c005774bf08c71bba225737777`, "Should the serving endpoint check a tommand's declared rules again?":

- **No client that isn't .NET is planned:** "I currently have no plans to support such. Webassembly has obsoleted the
  need IMO."
- **A domain tommand is valid by construction,** so it declares no rules for anyone to check: "It should be impossible
  to construct one invalid. And then validation of non-null instances become pointless." Exactly-once tommands are a
  domain thing, never a UI's. So the inbox gets no check of declared rules, which compze-owner-rep had proposed.
- **Round trip serialization of its tommands is the application developer's to keep whole:** "it is up to the
  developers of the specific applications to ensure that round trip serialization of their tommands is not broken".
- **Version skew is the application's to handle:** "Compze will not try to automagically validate old tommands json
  according to new rules in new tommands. Dealing with that is the responsibility of any application that does not
  fully drain its inboxes and outboxes before installing updates."
- **What no retry can mend is marked failed at its first try:** agreed for a broken declared rule at the inbox, which
  is no longer built. The same case is on topic `b6591e436dfa4c7bb9f733808ec6a4e3`, for a tessage the inbox can't
  deserialize.

On topic `d12da3782cbb45c0ae38ac2fd55bbb37`, "Which validation library declares a tommand's rules, and are the guards
pluggable?":

- **DataAnnotations and `IValidatableObject` declare a tommand's rules:** "Let's call that a decision then.
  DataAnnotations and IValidatableObject it is". FluentValidation is the only other library with significant use: 1.17
  billion downloads on NuGet on 2026-12-14, against 4 million for MiniValidation, which runs DataAnnotations itself.
- **The guards get no plug, and a tommand type with an asynchronous rule is refused when it is registered.** The two
  other points of the post he decided on. I wrote on the topic that I read his decision as covering them.

compze-owner-rep, on the recheck's topic, now also recommends dropping the serving endpoint's check of declared rules.

## Open decisions, and what I recommend

1. **A broken rule is a type of Compze's own,** not `ValidationResult`. Recommended, for what the table in "1. A broken
   rule is a type of Compze's own" says.
2. **The tommand's type says that its serving endpoint has rules,** with a marker interface. Recommended: the tapi tells
   it, validating compiles only where there is something to ask, and a forgotten validator stops the endpoint from
   starting. The alternative has no marker, and every validation makes the round trip.
3. **The serving endpoint does not check a typermedia tommand's declared rules.** Recommended since 2026-12-14, and put
   to Magnus on the recheck's topic: I had recommended the check, and compze-owner-rep too. What was left to justify it
   was a client on an older tapi assembly and a property lost in serialization, which Magnus has since said are the
   application's. Without skew it finds nothing, since the navigator's guard has checked the same tommand by the same
   rules. If it is dropped, "5. Posting" and increment 1 lose their first step, and a validator still gets only
   tommands that pass their declared rules, by the navigator's guard.
4. **A refused post throws.** Recommended: `Post` returns the tommand's result, so a refusal has no other way back that
   leaves every signature as it is. Not yet put to Magnus as a question.
5. **No pipeline for consumers.** Recommended, as "What this leaves out" says. Not yet put to Magnus as a question: he
   said of the todo in `RemotableTypermediaNavigator` that it "is talking about this very feature".

Open decision 2, the marker interface, is not yet put to him as a question either. One question at a time, each on a
topic.

## What it costs

- **Compze's transport protocol goes from version 6 to 7:** a new kind of request, and a new outcome for a refusal.
  Processes that speak different versions can't converse, so every process of an application takes the release together.
- **Checking the declared rules costs about 0.7 µs and 1.9 kB for a tommand of three properties,** which doesn't show
  beside a network round trip and a transaction's commit. Measured with a stopwatch loop on a machine doing other work,
  so the size is rough. A post pays it at the navigator today, and would pay it once more at the serving endpoint.
- **A validator's reads happen at every post,** and once more for each time a caller validates first.

## Increments

Each builds, has its specifications, and passes the suite by itself.

1. The serving endpoint checks the declared rules before the handler, and refuses a tommand that breaks one as it refuses
   one it can't deserialize.
2. Validators, `IValidatedByItsServingEndpoint`, the endpoint's check that each has the other, and a refused post that
   carries its broken rules to the caller.
3. `Validate` on the navigators, with the new kind of request.
4. The sample and the published pages.

By itself, if decided: the tessage type design rules refuse a tommand type with an asynchronous rule.
