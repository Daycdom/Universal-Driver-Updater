namespace Udu.Core.Tests;

public class DeliberateFailure
{
    [Fact]
    public void Proves_that_a_failing_test_fails_the_build() => Assert.Fail("Deliberate");
}
