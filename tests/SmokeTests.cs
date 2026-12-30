namespace Apoptosis.Tests;

public class SmokeTests
{
    [Xunit.Fact]
    public void The_rules_do_not_need_Godot() =>
        Xunit.Assert.DoesNotContain(System.Reflection.Assembly.Load("Apoptosis.Rules").GetReferencedAssemblies(), a => a.Name!.StartsWith("Godot"));
}
