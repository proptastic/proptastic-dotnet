using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Running;
using Proptastic.Specs;

namespace Proptastic;

/// <summary>
/// Building the models the tests follow, before the tests (the contract's <c>modelBuild</c> binding):
/// each spec in <c>models/tla</c> with a config of its own name, <c>&lt;M&gt;.tla</c> and
/// <c>&lt;M&gt;.cfg</c>, model-checked by TLC through the module proptastic writes, its state graph
/// written beside it, <c>&lt;M&gt;.dot</c>, to commit; and the Lake project in <c>models/lean</c>
/// built, so <c>Lean(…)</c> has its program. TLC is the setting <c>PROPTASTIC_TLC</c>, the path to
/// TLA+'s <c>tla2tools.jar</c>, run with <c>java</c> from <c>JAVA_HOME</c>, else the <c>PATH</c>;
/// Lake is found on the <c>PATH</c>, in <c>$ELAN_HOME/bin</c> or in <c>~/.elan/bin</c>.
/// <c>PROPTASTIC_MODELS</c> moves the models' folder. The models are those of the test project the
/// calling file is in.
/// </summary>
public static class Models
{
    /// <summary>
    /// Writes each spec's state graph beside it, <c>models/tla/&lt;M&gt;.dot</c>, and builds the Lean
    /// models in <c>models/lean</c>, printing what it did. A spec with more than 10,000 states gets
    /// no graph, and any there is deleted: a test follows it by TLC traces. Without Lake it says how
    /// to install it and builds no Lean model. It throws an <see cref="InvalidOperationException"/>
    /// when <c>PROPTASTIC_TLC</c> isn't set and there's a spec to check, once the Lean models are
    /// built, or when TLC can't check one or <c>lake build</c> fails, saying what went wrong.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Build([CallerFilePath] string file = "")
    {
        var place = ModelsPlace.Of(file, Assembly.GetCallingAssembly());
        try
        {
            Lined(place.Built(new Lake()));
        }
        catch (ModelsFailure failure)
        {
            Lined(failure.Said);
            throw new InvalidOperationException(failure.Message, failure);
        }
    }

    /// <summary>
    /// Checks that each spec's state graph, <c>models/tla/&lt;M&gt;.dot</c>, is the one TLC dumps from
    /// it now, and that a spec too big for one has none, so a spec and the graph its tests follow
    /// can't drift apart: call it from a test. It throws an <see cref="InvalidOperationException"/>
    /// when a graph there isn't TLC's, naming it and how to write it again, or when it can't check.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Check([CallerFilePath] string file = "")
    {
        try
        {
            ModelsPlace.Of(file, Assembly.GetCallingAssembly()).Checked();
        }
        catch (ModelsFailure failure)
        {
            throw new InvalidOperationException(failure.Message, failure);
        }
    }

    private static void Lined(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            Printed.Out.WriteLine(line);
        }
    }
}
