# Synchronous condition waits with every thread-pool worker held

| Public contract | What the specification observes |
| --- | --- |
| `IAwaitableCriticalSection.TryAwait` | After the waiter evaluates a false condition, another thread updates it. The waiter returns while every pool worker is still held. The matrix runs this on the monitor and both mutex scopes. |
