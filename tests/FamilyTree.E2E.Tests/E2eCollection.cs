using Xunit;

// Collections run in parallel by default; E2eAppFixture binds a hardcoded port
// (44777), so two fixture instances (one per collection using it) racing to bind
// that port at the same time would break both. Only matters now that a second
// collection exists (see E2eIsolatedCollection) — sequential is also just correct
// for E2E tests driving one shared app instance regardless.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace FamilyTree.E2E.Tests;

[CollectionDefinition("E2E")]
public class E2eCollection : ICollectionFixture<E2eAppFixture>;

// A dedicated collection (its own E2eAppFixture instance — separate app process,
// separate database) for tests that shouldn't share app/circuit state with the
// main "E2E" collection. Added after CsrfProtectionTests.DoLogout_WithoutAntiforgeryToken_
// DoesNotSignTheUserOut was found to reliably break whichever test ran immediately
// after it in the shared collection (GoldenPathTests timing out waiting on a
// dropdown option) — root cause not fully pinned down (leading theory: something
// about that test's two real Blazor circuits plus a raw forged POST leaves a DB
// connection/transaction in a state that blocks the next test's query), so
// isolating it is the pragmatic fix pending deeper investigation.
[CollectionDefinition("E2E-Isolated")]
public class E2eIsolatedCollection : ICollectionFixture<E2eAppFixture>;

// The production registration mode (InviteOnly); see InviteOnlyAppFixture.
[CollectionDefinition("E2E-InviteOnly")]
public class E2eInviteOnlyCollection : ICollectionFixture<InviteOnlyAppFixture>;

// Its own app process, because its five sign-ins are all that /auth/do-login allows.
[CollectionDefinition("E2E-Placement")]
public class E2ePlacementCollection : ICollectionFixture<InviteOnlyAppFixture>;

// Writing and reading stories: one sign-in per test, kept off the full collections above.
[CollectionDefinition("E2E-Stories")]
public class E2eStoriesCollection : ICollectionFixture<InviteOnlyAppFixture>;

// A process of its own, for its sign-in.
[CollectionDefinition("E2E-Photos")]
public class E2ePhotosCollection : ICollectionFixture<InviteOnlyAppFixture>;

// Slows the connection down, so it has a process to itself.
[CollectionDefinition("E2E-Typing")]
public class E2eTypingCollection : ICollectionFixture<InviteOnlyAppFixture>;

// Its sign-in would be the shared app's sixth in 15 minutes, one more than the site allows
// (found in CI, 2026-12-27: the next test never got past the sign-in page).
[CollectionDefinition("E2E-Layouts")]
public class E2eLayoutsCollection : ICollectionFixture<E2eAppFixture>;
