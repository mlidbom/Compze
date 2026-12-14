# Tommand validation: declared rules, the serving endpoint's rules, and a refusal a caller can use

> A proposal for discussion with Magnus, written 2026-12-14. Nothing here is implemented, and only what "Decided" lists
> is decided. Every sname in it is provisional. Its topics:
>
> - `3654ee6bfc8c4aa38dca97431ec958ca`, "Tommand validation today: the inventory", which it follows from.
> - `83b320946654409c9bee6ecc196b1bf0`, "Designing tommand validation at the serving endpoint", where it is discussed.
> - `82fbb5c005774bf08c71bba225737777`, "Should the serving endpoint check a tommand's declared rules again?", which is
>   decision 5 below.

**A tommand's serving endpoint gets rules of its own, registered beside the tommand's handler. Compze runs them in two
places: when a caller asks whether the endpoint would accept a tommand, executing nothing, and at every post, before the
handler. Both answer the same way: a list of failures, each a message and the members it concerns.** The rules a tommand
declares itself, with DataAnnotations, stay the standard library's: a UI checks them before it posts, and Compze only
guards against a caller that didn't.

## What a caller can find out today

| Question | Answer today |
|---|---|
| Does this tommand break a rule it declares itself? | Whoever holds it runs DataAnnotations' `Validator`, or their UI framework does. |
| I posted one that does. | The navigator throws an internal exception with the failures as text, before sending. |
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
- **Failure:** one reason a tommand is invalid: a message for a human, and the snames of the members it concerns.
- **Validating:** asking the serving endpoint for a tommand's failures, without executing it.
- **Refusing:** the serving endpoint not running a posted tommand's handler, because its validator found failures.

## The design

### 1. A failure is DataAnnotations' `ValidationResult`

A message and member snames is what `System.ComponentModel.DataAnnotations.ValidationResult` already is, what the
declared rules already produce, and what MVC, Blazor and the MVVM toolkits already turn into a message beside a field.
So Compze adds no type of its own: validators return `ValidationResult`s, validating answers them, and a refusal carries
them. A UI then shows the serving endpoint's failures as it shows those of the declared rules.

A failure with no member snames concerns the tommand as a whole.

### 2. The declared rules stay the standard library's

A UI checks a tommand's declared rules before it posts, with `System.ComponentModel.DataAnnotations.Validator`, or its UI
framework does: MVC's model binding and Blazor's `DataAnnotationsValidator` both do. Compze adds nothing to that, and
makes no check of its own public. The navigator's guard runs the standard call, and nothing else:

```csharp
Validator.TryValidateObject(tommand, new ValidationContext(tommand), failures, validateAllProperties: true);
```

- **The guard stays what it is:** it throws at a caller that posts a tommand that breaks a declared rule. That is a bug
  in the caller, so its exception stays internal: nobody catches it.
- **A UI that checks less than the guard hears it at the first such post.** The usual slip is to leave out
  `validateAllProperties: true`: of the attributes on properties, only `[Required]` is then checked.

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
  `IScopeResolver`, and returns failures. It changes nothing. It has a synchronous and an asynchronous form.
- **It gets only tommands that pass their declared rules.** Compze checks those first, at the serving endpoint too, so a
  validator can call `Email.Parse(tommand.Email)` without a thought. This is decision 2 below.
- **The endpoint refuses to start** when it handles a tommand type that says `IValidatedByItsServingEndpoint` and has no
  validator for it, or has a validator for a type that doesn't say so.

### 4. Validating: a third verb, beside getting and posting

```csharp
IReadOnlyCollection<ValidationResult> failures = await navigator.ValidateAsync(tommand, cancellationToken);
```

- **It asks only what the standard library can't answer:** whether the serving endpoint's rules accept the tommand. It
  takes only a tommand whose type says `IValidatedByItsServingEndpoint`, so asking about any other doesn't compile.
- **The tommand goes to the endpoint that serves it,** routed as a post of it would be. The endpoint runs the validator in
  a scope of its own with no transaction, as a tuery, and answers the failures. No handler runs.
- **The guard applies as at a post:** a tommand that breaks a declared rule throws at the caller, before anything is sent.
  So a UI asks once its own check of the declared rules passes.

On the wire it is a new kind of request that carries the tommand, not a tuery type of its own. So it needs no type
mapping, and it can't be routed anywhere but where the tommand is served.

### 5. Posting: the same rules, before the handler

The serving endpoint, on every post:

1. Checks the declared rules, which is decision 5 below.
2. Runs the validator: for an at-most-once tommand inside its unit of work, so that the validator and the handler read in
   one transaction.
3. Runs the handler, only if there were no failures.

The two steps find different things, which reach the caller differently:

- **A broken declared rule is a bug in the caller,** which got past its guard: a client built against an older tapi
  assembly, or a property that didn't survive serialization. The endpoint refuses the tommand as it refuses one it can't
  deserialize today: the caller gets `TessageNotExecutedException`, with the failures as text.
- **The validator's failures are a refusal,** which a correct caller can meet, and shows its user:

```csharp
try { account = await navigator.PostAsync(tommand, cancellationToken); }
catch(TommandRefusedException refused) { Show(refused.Failures); }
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
- `RegisterController` adds the serving endpoint's failures to `ModelState` with one loop, beside those MVC found itself.
- `LogIn` keeps its result. A failed login is no refusal: it happened, and the account records it, as
  `IAccountTevent.LoginFailed`. That is the line between the two: a refusal does nothing.

## What this leaves out

- **Exactly-once tommands.** Nobody waits for their answer, so there is nobody to tell. Their sender's guard stays.
- **Whether a tommand can be posted at all, before it is filled in:** Cloyt's `TommandOffered`. It asks about the state of
  what the tommand acts on, and the resource that hands the tommand out answers it. A validator can't: it gets only
  tommands that pass their declared rules, and a tommand nobody has filled in doesn't. A resource member type for it could
  come later, and its handler could then share the domain's method with the validator.
- **A failure a program can tell apart,** as the `Reason` of Cloyt's `RefusalAnswer`. A `ValidationResult` has only its
  message and its members.
- **Messages in the caller's language.** A validator's messages are made at the serving endpoint, in its culture.
- **A step that validates, in a `NavigationSpecification`.**
- **A pipeline that consumers add steps to.** The todo in `RemotableTypermediaNavigator` asks for one, for "tommand
  validation, caching layers etc.". Validation needs two fixed steps, one in the navigator and one before the handler,
  and no consumer has asked to add a step of their own.

## Decided

By Magnus, 2026-12-14, on topic `3654ee6bfc8c4aa38dca97431ec958ca`, "Tommand validation today: the inventory":

- **Compze is no middleman to the standard validation library.** It makes no check of the declared rules public: "I
  don't see why compze should be acting middle man to the standard validation library".
- **The navigator's check is a guard,** not something a UI uses: "The UI should check for that type of validation error
  before sending. The navigator just guards against a UI that messed up and throws if it did."

## Open decisions, and what I recommend

1. **Failures are `ValidationResult`s,** not a type of Compze's. Recommended: every UI framework already understands
   them, and Compze's own type would add only the word a program tells apart.
2. **A validator gets only tommands that pass their declared rules.** Recommended: nobody can write a validator that
   breaks on malformed input, and it is what the guard already means. The price: a UI asks the serving endpoint only
   once the whole form passes its declared rules, so "Email is already registered" shows only once the password is valid
   too. The alternative lets a tommand that breaks a declared rule through to the validator, and every validator must
   then tolerate whatever a half-filled form holds.
3. **The tommand's type says that its serving endpoint has rules,** with a marker interface. Recommended: the tapi tells
   it, the navigator makes the round trip only where there is something to ask, and a forgotten validator stops the
   endpoint from starting. The alternative has no marker, and every validation makes the round trip.
4. **A refused post throws.** Recommended: `Post` returns the tommand's result, so a refusal has no other way back that
   leaves every signature as it is.
5. **The serving endpoint checks the declared rules again.** Recommended, and decision 2 depends on it. It has a topic of
   its own.
6. **No pipeline for consumers.** Recommended, as "What this leaves out" says.

## What it costs

- **Compze's transport protocol goes from version 6 to 7:** a new kind of request, and a new outcome for a refusal.
  Processes that speak different versions can't converse, so every process of an application takes the release together.
- **Checking the declared rules costs about 0.7 µs and 1.9 kB for a tommand of three properties,** a bit more than twice a
  System.Text.Json round trip of the same tommand. Measured with a stopwatch loop on a machine doing other work, so the
  size is rough. A post pays it at the navigator today, and would pay it once more at the serving endpoint.
- **A validator's reads happen at every post,** and once more for each time a caller validates first.

## Increments

Each builds, has its specifications, and passes the suite by itself.

1. The serving endpoint checks the declared rules before the handler, and refuses a tommand that breaks one as it refuses
   one it can't deserialize.
2. Validators, `IValidatedByItsServingEndpoint`, the endpoint's check that each has the other, and a refused post that
   carries its failures to the caller.
3. `Validate` on the navigators, with the new kind of request.
4. The sample and the published pages.
