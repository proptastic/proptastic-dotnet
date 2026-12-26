using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Proptastic.Cover;

/// <summary>
/// Rewrites one assembly's IL so steps on threads switch inside it, as <c>Proptastic.Sync</c>'s
/// types do: a point before each <c>Interlocked</c> and <c>Volatile</c> call, each volatile
/// field's read or write, and each release or set of a semaphore or an event, named for what it
/// does and where, <c>increments at Counter.cs:12</c>; <c>Monitor</c>'s and
/// <c>System.Threading.Lock</c>'s calls, so <c>lock</c> too, the waits of semaphores, events,
/// countdowns, barriers, wait handles and reader-writer locks, what starts work on another thread,
/// <c>Task.Run</c>, <c>Task.Factory.StartNew</c>, the thread pool, a thread's start and
/// <c>Parallel</c>'s loops, and the waits for that work, <c>Thread.Sleep</c> and
/// <c>ConfigureAwait</c> to <c>Proptastic.Sync.Points</c>' in their place; and before each call
/// that runs code outside the schedule, <c>Parallel.ForAsync</c>, a note that it did, which a
/// pass says.
/// The assembly is marked with <c>SwitchPointsAttribute</c>.
/// </summary>
internal sealed class SwitchPoints
{
    /// <summary>The namespace of the types the rewritten code calls.</summary>
    internal const string Sync = "Proptastic.Sync";

    /// <summary>What a point before each call of these says it does, by its type and its name.</summary>
    private static readonly Dictionary<(string Type, string Method), string> Verbs = new()
    {
        [("System.Threading.Interlocked", "Increment")] = "increments",
        [("System.Threading.Interlocked", "Decrement")] = "decrements",
        [("System.Threading.Interlocked", "Add")] = "adds",
        [("System.Threading.Interlocked", "Exchange")] = "exchanges",
        [("System.Threading.Interlocked", "CompareExchange")] = "compares and exchanges",
        [("System.Threading.Interlocked", "And")] = "ands",
        [("System.Threading.Interlocked", "Or")] = "ors",
        [("System.Threading.Interlocked", "Read")] = "reads",
        [("System.Threading.Volatile", "Read")] = "reads",
        [("System.Threading.Volatile", "Write")] = "writes",
        [("System.Threading.Thread", "Yield")] = "yields",
        [("System.Threading.SemaphoreSlim", "Release")] = "releases",
        [("System.Threading.Semaphore", "Release")] = "releases",
        [("System.Threading.Mutex", "ReleaseMutex")] = "releases",
        [("System.Threading.ManualResetEventSlim", "Set")] = "sets",
        [("System.Threading.ManualResetEventSlim", "Reset")] = "resets",
        [("System.Threading.EventWaitHandle", "Set")] = "sets",
        [("System.Threading.EventWaitHandle", "Reset")] = "resets",
        [("System.Threading.CountdownEvent", "Signal")] = "signals",
        [("System.Threading.CountdownEvent", "AddCount")] = "adds to a countdown",
        [("System.Threading.CountdownEvent", "TryAddCount")] = "adds to a countdown",
        [("System.Threading.CountdownEvent", "Reset")] = "resets",
        [("System.Threading.Barrier", "AddParticipant")] = "joins a barrier",
        [("System.Threading.Barrier", "AddParticipants")] = "joins a barrier",
        [("System.Threading.Barrier", "RemoveParticipant")] = "leaves a barrier",
        [("System.Threading.Barrier", "RemoveParticipants")] = "leaves a barrier",
        [("System.Threading.ReaderWriterLockSlim", "ExitReadLock")] = "unlocks",
        [("System.Threading.ReaderWriterLockSlim", "ExitWriteLock")] = "unlocks",
        [("System.Threading.ReaderWriterLockSlim", "ExitUpgradeableReadLock")] = "unlocks",
    };

    /// <summary>Calls in place of which <c>Points</c> has its own, by type and name: the name of its, and whether it's told the caller, so it can name a lock by the field holding it.</summary>
    private static readonly Dictionary<(string Type, string Method), (string Name, bool Owner)> Instead = new()
    {
        [("System.Threading.Monitor", "Enter")] = ("MonitorEnter", true),
        [("System.Threading.Monitor", "TryEnter")] = ("MonitorTryEnter", true),
        [("System.Threading.Monitor", "Exit")] = ("MonitorExit", false),
        [("System.Threading.Monitor", "Wait")] = ("MonitorWait", false),
        [("System.Threading.Monitor", "Pulse")] = ("MonitorPulse", false),
        [("System.Threading.Monitor", "PulseAll")] = ("MonitorPulseAll", false),
        [("System.Threading.Lock", "Enter")] = ("LockEnter", true),
        [("System.Threading.Lock", "TryEnter")] = ("LockTryEnter", true),
        [("System.Threading.Lock", "Exit")] = ("LockExit", false),
        [("System.Threading.Lock", "EnterScope")] = ("EnterScope", true),
        [("System.Threading.Lock/Scope", "Dispose")] = ("ExitScope", false),
        [("System.Threading.Tasks.Task", "ConfigureAwait")] = ("ConfigureAwait", false),
        [("System.Threading.Tasks.Task`1", "ConfigureAwait")] = ("ConfigureAwait", false),
        [("System.Threading.SemaphoreSlim", "Wait")] = ("SemaphoreWait", true),
        [("System.Threading.SemaphoreSlim", "WaitAsync")] = ("SemaphoreWaitAsync", true),
        [("System.Threading.ManualResetEventSlim", "Wait")] = ("EventWait", true),
        [("System.Threading.CountdownEvent", "Wait")] = ("CountdownWait", true),
        [("System.Threading.Barrier", "SignalAndWait")] = ("BarrierSignalAndWait", true),
        [("System.Threading.WaitHandle", "WaitOne")] = ("HandleWaitOne", true),
        [("System.Threading.WaitHandle", "WaitAll")] = ("WaitAll", true),
        [("System.Threading.WaitHandle", "WaitAny")] = ("WaitAny", true),
        [("System.Threading.ReaderWriterLockSlim", "EnterReadLock")] = ("EnterReadLock", true),
        [("System.Threading.ReaderWriterLockSlim", "EnterWriteLock")] = ("EnterWriteLock", true),
        [("System.Threading.ReaderWriterLockSlim", "EnterUpgradeableReadLock")] = ("EnterUpgradeableReadLock", true),
        [("System.Threading.ReaderWriterLockSlim", "TryEnterReadLock")] = ("TryEnterReadLock", true),
        [("System.Threading.ReaderWriterLockSlim", "TryEnterWriteLock")] = ("TryEnterWriteLock", true),
        [("System.Threading.ReaderWriterLockSlim", "TryEnterUpgradeableReadLock")] = ("TryEnterUpgradeableReadLock", true),
        [("System.Threading.Tasks.Task", "Run")] = ("TaskRun", false),
        [("System.Threading.Tasks.TaskFactory", "StartNew")] = ("StartNew", false),
        [("System.Threading.ThreadPool", "QueueUserWorkItem")] = ("QueueUserWorkItem", false),
        [("System.Threading.ThreadPool", "UnsafeQueueUserWorkItem")] = ("UnsafeQueueUserWorkItem", false),
        [("System.Threading.Thread", ".ctor")] = ("NewThread", false),
        [("System.Threading.Thread", "Start")] = ("ThreadStart", false),
        [("System.Threading.Thread", "UnsafeStart")] = ("ThreadUnsafeStart", false),
        [("System.Threading.Thread", "Join")] = ("ThreadJoin", true),
        [("System.Threading.Tasks.Task", "Wait")] = ("TaskWait", true),
        [("System.Threading.Tasks.Task", "WaitAll")] = ("WaitAll", true),
        [("System.Threading.Tasks.Task", "WaitAny")] = ("WaitAny", true),
        [("System.Threading.Tasks.Task`1", "get_Result")] = ("TaskResult", true),
        [("System.Runtime.CompilerServices.TaskAwaiter", "GetResult")] = ("AwaiterResult", false),
        [("System.Runtime.CompilerServices.TaskAwaiter`1", "GetResult")] = ("AwaiterResult", false),
        [("System.Threading.Tasks.Parallel", "For")] = ("ParallelFor", false),
        [("System.Threading.Tasks.Parallel", "ForEach")] = ("ParallelForEach", false),
        [("System.Threading.Tasks.Parallel", "Invoke")] = ("ParallelInvoke", false),
    };

    /// <summary>Types whose calls run code outside the schedule, or wait in a way it doesn't see, by type and the names of those calls: those <c>Points</c> has none in place of, as <c>Parallel.ForAsync</c> or a loop that takes its state.</summary>
    private static readonly Dictionary<string, string[]> Outside = new()
    {
        ["System.Threading.Tasks.Task"] = ["Run", "Wait", "WaitAll", "WaitAny"],
        ["System.Threading.Tasks.TaskFactory"] = ["StartNew"],
        ["System.Threading.Tasks.Parallel"] = ["For", "ForEach", "Invoke", "ForAsync", "ForEachAsync"],
        ["System.Threading.ThreadPool"] = ["QueueUserWorkItem", "UnsafeQueueUserWorkItem"],
        ["System.Threading.Thread"] = ["Start", "UnsafeStart", "Join"],
        ["System.Threading.SemaphoreSlim"] = ["Wait", "WaitAsync"],
        ["System.Threading.ManualResetEventSlim"] = ["Wait"],
        ["System.Threading.WaitHandle"] = ["WaitOne", "WaitAll", "WaitAny"],
        ["System.Threading.ReaderWriterLockSlim"] = ["EnterReadLock", "EnterWriteLock", "EnterUpgradeableReadLock", "TryEnterReadLock", "TryEnterWriteLock"],
        ["System.Threading.CountdownEvent"] = ["Wait"],
        ["System.Threading.Barrier"] = ["SignalAndWait"],
    };

    private readonly ModuleDefinition sync;
    private readonly TypeDefinition points;

    internal SwitchPoints(ModuleDefinition sync)
    {
        this.sync = sync;
        points = sync.GetType(Sync, "Points")
            ?? throw new InvalidOperationException($"{sync.FileName} has no {Sync}.Points: a Proptastic.Sync before the build step rewrote plain code");
    }

    /// <summary>The types of the module it rewrites now whose fields get no point: in the tests', the tests, their steps and what those hold; none in the code under test.</summary>
    private HashSet<TypeDefinition> held = [];

    /// <summary>
    /// Rewrites every method of <paramref name="module"/> with a body: how many places it rewrote.
    /// Each read and write of a field threads may share gets a point, as Java's agent gives the
    /// classes of the packages it's named, tests among them. In the tests, not
    /// <paramref name="underTest"/>, the types that call proptastic, the tests themselves, and the
    /// steps and what they hold, which the compiler writes, get none, so a class the tests declare
    /// and test is searched as code under test is. A module already rewritten is left as it is, and
    /// counts none.
    /// </summary>
    internal int Rewrite(ModuleDefinition module, bool underTest)
    {
        if (Marked(module))
        {
            return 0;
        }
        held = underTest ? [] : Held(module);
        var places = 0;
        foreach (var method in module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody))
        {
            places += Rewritten(module, method);
        }
        var marker = sync.GetType(Sync, "SwitchPointsAttribute").Methods.Single(method => method.IsConstructor);
        module.Assembly.CustomAttributes.Add(new CustomAttribute(module.ImportReference(marker)));
        return places;
    }

    /// <summary>Whether <paramref name="module"/> was rewritten already.</summary>
    internal static bool Marked(ModuleDefinition module) =>
        module.Assembly.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == $"{Sync}.SwitchPointsAttribute");

    private int Rewritten(ModuleDefinition module, MethodDefinition method)
    {
        var where = new Where(method);
        var body = Il.Open(method);
        var count = 0;
        foreach (var instruction in body.Instructions.ToList())
        {
            count += One(module, body, instruction, where) ? 1 : 0;
        }
        Il.Finish(body);
        return count;
    }

    /// <summary>Rewrites <paramref name="instruction"/> where it's one of these: whether it was.</summary>
    private bool One(ModuleDefinition module, MethodBody body, Instruction instruction, Where where)
    {
        if (instruction.OpCode == OpCodes.Volatile && instruction.Next?.Operand is FieldReference field)
        {
            var verb = instruction.Next.OpCode == OpCodes.Stfld || instruction.Next.OpCode == OpCodes.Stsfld ? "writes" : "reads";
            Il.Before(body, instruction, Said(module, $"{verb} {field.DeclaringType.Name}.{field.Name}", "Point"));
            return true;
        }
        if (FieldAt(module, body, instruction, where) || CellAt(module, body, instruction, where))
        {
            return true;
        }
        return instruction.OpCode.Code is (Code.Call or Code.Callvirt or Code.Newobj) && instruction.Operand is MethodReference called
            && Call(module, (body, instruction, called), where);
    }

    /// <summary>A point before <paramref name="instruction"/> where it reads or writes a field threads may share, but one of a type <see cref="held"/> names, <c>writes Counter.count at Counter.cs:12</c>: whether it was one.</summary>
    private bool FieldAt(ModuleDefinition module, MethodBody body, Instruction instruction, Where where)
    {
        if (Shared(body.Method, instruction) is not { } shared || held.Contains(shared.DeclaringType))
        {
            return false;
        }
        var verb = instruction.OpCode.Code is Code.Stfld or Code.Stsfld ? "writes" : "reads";
        Il.Before(body, instruction, Said(module, $"{verb} {shared.DeclaringType.Name}.{Plain(shared.Name)} {where.At(instruction)}", "Point"));
        return true;
    }

    /// <summary>
    /// A point before <paramref name="instruction"/> where it reads or writes an F# ref cell, but in
    /// a method of a type <see cref="held"/> names, <c>writes Counter.count at Counter.cs:12</c>, as before a field's;
    /// <c>incr</c> and <c>decr</c> taken apart, a point before the read and the write: whether it was one.
    /// </summary>
    private bool CellAt(ModuleDefinition module, MethodBody body, Instruction instruction, Where where)
    {
        if (held.Contains(body.Method.DeclaringType) || instruction.OpCode.Code is not (Code.Call or Code.Callvirt) || instruction.Operand is not MethodReference called
            || RefCells.Does(called) is not { } verb)
        {
            return false;
        }
        var said = $"{RefCells.Named(instruction, body.Method)} {where.At(instruction)}";
        List<Instruction> Point(string does) => Said(module, $"{does} {said}", "Point");
        if (verb == "adds")
        {
            RefCells.TakeApart(module, body, instruction, Point);
        }
        else
        {
            Il.Before(body, instruction, Point(verb));
        }
        return true;
    }

    /// <summary>
    /// The field <paramref name="instruction"/> reads or writes, where it's state threads may
    /// share, as Java's agent puts a point before each such read and write: a field of a class of
    /// this assembly, or a local a lambda captured, neither readonly nor a constant, read or written
    /// outside its own type's constructor, with no <c>volatile.</c> before it, which has its point
    /// already. Not a field of a struct, which a thread holds a copy of, nor of the state machine
    /// the compiler writes for an async method or an iterator, nor its cache of lambdas.
    /// </summary>
    private static FieldDefinition? Shared(MethodDefinition method, Instruction instruction)
    {
        var field = instruction.OpCode.Code is Code.Ldfld or Code.Stfld or Code.Ldsfld or Code.Stsfld && instruction.Previous?.OpCode != OpCodes.Volatile
            ? instruction.Operand as FieldDefinition
            : null;
        return field is null || field.IsInitOnly || field.IsLiteral || Unshared(method, field.DeclaringType) || CellRead(instruction, field) ? null : field;
    }

    /// <summary>
    /// The types of the tests' <paramref name="module"/> whose fields get no point: those whose
    /// methods call proptastic, as a test class does, and those the compiler writes, a lambda's
    /// closure, <c>&lt;&gt;c__DisplayClass3_0</c>, or F#'s, <c>steps@12</c>.
    /// </summary>
    private static HashSet<TypeDefinition> Held(ModuleDefinition module) =>
        [.. module.GetTypes().Where(type => Written(type) || CallsProptastic(type))];

    /// <summary>Whether the compiler wrote <paramref name="type"/>: its name has a character C# and F# keep for their own, <c>&lt;</c> or <c>@</c>.</summary>
    private static bool Written(TypeDefinition type) =>
        type.Name.StartsWith('<') || type.Name.Contains('@', StringComparison.Ordinal);

    /// <summary>Whether a method of <paramref name="type"/> calls Proptastic or Proptastic.FSharp, as a test does: not Proptastic.Sync, which code under test calls too.</summary>
    private static bool CallsProptastic(TypeDefinition type) =>
        type.Methods.Where(method => method.HasBody).SelectMany(method => method.Body.Instructions)
            .Any(instruction => instruction.Operand is MemberReference { DeclaringType.Scope: AssemblyNameReference { Name: "Proptastic" or "Proptastic.FSharp" } });

    /// <summary>
    /// Whether <paramref name="instruction"/> reads <paramref name="field"/> only to reach the F#
    /// ref cell it holds, whose read or write after has the point (<see cref="RefCells"/>).
    /// </summary>
    private static bool CellRead(Instruction instruction, FieldDefinition field) =>
        instruction.OpCode.Code is Code.Ldfld or Code.Ldsfld && field.FieldType.GetElementType().FullName == RefCells.Cell;

    /// <summary>Whether no two threads share <paramref name="type"/>'s fields as <paramref name="method"/> reaches them: in its own constructor, a struct's, or a state machine's.</summary>
    private static bool Unshared(MethodDefinition method, TypeDefinition type) =>
        (method.IsConstructor && method.DeclaringType == type) || type.IsValueType || Machine(type);

    /// <summary>Whether <paramref name="type"/> is one the compiler writes that no two threads share: an async method's or an iterator's state machine, <c>&lt;Read&gt;d__3</c>, or the cache of a class's lambdas, <c>&lt;&gt;c</c>.</summary>
    private static bool Machine(TypeDefinition type) =>
        type.Name == "<>c" || (type.Name.StartsWith('<') && type.Name.Contains(">d__", StringComparison.Ordinal));

    /// <summary>A field's name as written: a property's backing field, <c>&lt;Count&gt;k__BackingField</c>, as its property, <c>Count</c>; a captured local, <c>count</c>.</summary>
    private static string Plain(string field) =>
        field.StartsWith('<') && field.IndexOf('>', StringComparison.Ordinal) is var end and > 1 ? field[1..end] : field;

    /// <summary>Rewrites the call <paramref name="site"/>, an instruction of a body and the method it calls, where it's one of these: whether it was.</summary>
    private bool Call(ModuleDefinition module, (MethodBody Body, Instruction Instruction, MethodReference Called) site, Where where)
    {
        var (body, instruction, called) = site;
        var key = (called.DeclaringType.GetElementType().FullName, called.Name);
        if (key is ("System.Threading.Thread", "Sleep"))
        {
            return Replaced(module, site, "Sleep", [.. Said(module, "sleeps " + where.At(instruction), null)]);
        }
        if (Verbs.TryGetValue(key, out var does))
        {
            Il.Before(body, instruction, Said(module, $"{does} {where.At(instruction)}", "Point"));
            return true;
        }
        if (Instead.TryGetValue(key, out var instead) && Replaced(module, site, instead.Name, instead.Owner ? Owner(module, body.Method) : []))
        {
            return true;
        }
        if (Outside.TryGetValue(key.Item1, out var names) && names.Contains(called.Name))
        {
            Il.Before(body, instruction, Said(module, $"{called.DeclaringType.Name.Split('`')[0]}.{called.Name} {where.At(instruction)}", "Unswitched"));
            return true;
        }
        return false;
    }

    /// <summary>The instructions that pass <paramref name="text"/> to <c>Points</c>' <paramref name="method"/>, or only load it, with none.</summary>
    private List<Instruction> Said(ModuleDefinition module, string text, string? method)
    {
        var said = new List<Instruction> { Instruction.Create(OpCodes.Ldstr, text) };
        if (method is not null)
        {
            said.Add(Instruction.Create(OpCodes.Call, module.ImportReference(points.Methods.Single(each => each.Name == method))));
        }
        return said;
    }

    /// <summary>
    /// Calls <c>Points</c>' <paramref name="name"/> in place of the method <paramref name="site"/> calls, with
    /// <paramref name="extra"/> loaded after its arguments, where <c>Points</c> has one that takes
    /// what it takes; leaves it where it hasn't, as a <c>Monitor.Wait</c> that exits its context.
    /// </summary>
    private bool Replaced(ModuleDefinition module, (MethodBody Body, Instruction Instruction, MethodReference Called) site, string name, List<Instruction> extra)
    {
        var (body, instruction, called) = site;
        if (Standing(called, name, extra.Count > 0 ? ExtraType(extra) : null) is not { } standing)
        {
            return false;
        }
        var replacing = Instantiated(module.ImportReference(standing), standing, called);
        if (extra.Count == 0)
        {
            (instruction.OpCode, instruction.Operand) = (OpCodes.Call, replacing);
            return true;
        }
        Il.Before(body, instruction, extra);
        var moved = (extra.Count == 1 ? instruction : extra[^1]).Next;
        (moved.OpCode, moved.Operand) = (OpCodes.Call, replacing);
        return true;
    }

    /// <summary><paramref name="replacing"/>, made for the generic arguments <paramref name="called"/> has, by its method or its type, where <paramref name="standing"/> is generic.</summary>
    private static MethodReference Instantiated(MethodReference replacing, MethodDefinition standing, MethodReference called)
    {
        var arguments = (called as GenericInstanceMethod)?.GenericArguments ?? (called.DeclaringType as GenericInstanceType)?.GenericArguments;
        if (!standing.HasGenericParameters || arguments is null)
        {
            return replacing;
        }
        var instance = new GenericInstanceMethod(replacing);
        foreach (var argument in arguments)
        {
            instance.GenericArguments.Add(argument);
        }
        return instance;
    }

    private static string ExtraType(List<Instruction> extra) => extra[0].OpCode == OpCodes.Ldstr ? "System.String" : "System.Object";

    /// <summary>
    /// <c>Points</c>' method <paramref name="name"/> that takes what <paramref name="called"/>
    /// takes, its instance first where it has one, then <paramref name="extra"/>, if any.
    /// </summary>
    private MethodDefinition? Standing(MethodReference called, string name, string? extra)
    {
        var takes = new List<string>();
        if (called.HasThis && called.Name != ".ctor")
        {
            var instance = called.DeclaringType.GetElementType();
            takes.Add(Shape(instance, false) + (instance.IsValueType ? "&" : ""));
        }
        takes.AddRange(called.Parameters.Select(parameter => Shape(parameter.ParameterType, false)));
        if (extra is not null)
        {
            takes.Add(extra);
        }
        return points.Methods.FirstOrDefault(method => method.Name == name
            && method.Parameters.Select(parameter => Shape(parameter.ParameterType, false)).SequenceEqual(takes));
    }

    /// <summary>
    /// A type as a parameter's is compared: by name, with its generic arguments, each generic
    /// parameter as <c>T</c> wherever it's declared; a generic type itself with a <c>T</c> for each
    /// of its parameters; by address, with <c>&amp;</c>.
    /// </summary>
    private static string Shape(TypeReference type, bool byAddress) => type switch
    {
        ByReferenceType reference => Shape(reference.ElementType, false) + "&",
        _ when byAddress => Shape(type, false) + "&",
        ArrayType array => Shape(array.ElementType, false) + "[]",
        GenericParameter => "T",
        GenericInstanceType generic => $"{generic.ElementType.FullName}<{string.Join(",", generic.GenericArguments.Select(argument => Shape(argument, false)))}>",
        _ when type.HasGenericParameters => $"{type.FullName}<{string.Join(",", type.GenericParameters.Select(_ => "T"))}>",
        _ => type.FullName,
    };

    /// <summary>
    /// The instructions that load the caller, so a lock is named by the field holding it: the
    /// instance, for a method of a class; the type, for a static method of one that isn't
    /// generic; else none.
    /// </summary>
    private static List<Instruction> Owner(ModuleDefinition module, MethodDefinition method)
    {
        if (method.HasThis && !method.DeclaringType.IsValueType)
        {
            return [Instruction.Create(OpCodes.Ldarg_0)];
        }
        if (!method.HasThis && !method.DeclaringType.HasGenericParameters)
        {
            var core = module.TypeSystem.CoreLibrary;
            var type = new TypeReference("System", "Type", module, core);
            var fromHandle = new MethodReference("GetTypeFromHandle", type, type)
            {
                Parameters = { new ParameterDefinition(new TypeReference("System", "RuntimeTypeHandle", module, core, valueType: true)) },
            };
            return [Instruction.Create(OpCodes.Ldtoken, method.DeclaringType), Instruction.Create(OpCodes.Call, fromHandle)];
        }
        return [Instruction.Create(OpCodes.Ldnull)];
    }

    /// <summary>Where an instruction of one method is in its source: <c>at Counter.cs:12</c>, by the sequence point before it, else <c>in Counter.Add</c>.</summary>
    private sealed class Where
    {
        private readonly Dictionary<Instruction, string> lines = [];
        private readonly string method;

        internal Where(MethodDefinition method)
        {
            this.method = $"in {method.DeclaringType.Name}.{method.Name}";
            var mapping = method.DebugInformation.HasSequencePoints ? method.DebugInformation.GetSequencePointMapping() : new Dictionary<Instruction, SequencePoint>();
            string? last = null;
            foreach (var instruction in method.Body.Instructions)
            {
                if (mapping.TryGetValue(instruction, out var point) && !point.IsHidden)
                {
                    last = $"at {Path.GetFileName(point.Document.Url.Replace('\\', '/'))}:{point.StartLine}";
                }
                if (last is not null)
                {
                    lines[instruction] = last;
                }
            }
        }

        internal string At(Instruction instruction) => lines.GetValueOrDefault(instruction) ?? method;
    }
}
