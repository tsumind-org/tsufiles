// PDFsharp reads arrays, dictionaries, streams whose /Length is another object, and the page tree recursively, with no
// limit: a small made-up PDF overflows the stack and the process dies, which no catch can prevent (Phase PS1). Every PDF
// is therefore opened through this class, which looks at it first and refuses it with an ordinary exception.
//
// The look is PDFsharp's own parser, not a second one that could understand the file differently (a "]" hidden in a
// string, an encrypted object stream): it runs on a thread with a large stack over a stream that measures, at each byte
// PDFsharp reads, how much stack is in use, and fails when that is more than any real file needs. Objects inside object
// streams are read from PDFsharp's own memory streams, so those are wrapped too. That takes PDFsharp's internals
// (its version is pinned; PdfSharpGuardTests fails when an update moves them). What was read is then checked
// without recursion: how deep objects nest, because PDFsharp also copies and writes them recursively, and the page tree.

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using TsuFiles.Engines.Hwp.Hwpx;

namespace TsuFiles.Engines.Pdf;

/// <summary>The PDF nests objects or pages deeper than PDFsharp can read without overflowing the stack.</summary>
internal sealed class PdfTooDeepException()
    : InvalidOperationException("The PDF is damaged or was made to crash programs: its objects or pages are nested too deeply.");

/// <summary>The only way to PDFsharp's <see cref="PdfReader"/> for a PDF that TsuFiles did not make itself.</summary>
internal static class PdfSharpGuard
{
    /// <summary>Arrays and dictionaries directly inside each other at most, and levels of the page tree; real files use a few.</summary>
    public const int MaxDepth = 256;

    /// <summary>Stack the parser may use: <see cref="MaxDepth"/> levels several times over, well below a pool thread's 1.5 MB.</summary>
    private const long MaxStackUse = 384 * 1024;

    /// <summary>Entries of the page tree always allowed; a tree that lists the same nodes over and over grows without end.</summary>
    private const int MinPageEntries = 100_000;

    /// <summary>As <see cref="PdfReader.Open(string, PdfDocumentOpenMode, PdfReaderOptions?)"/>.</summary>
    /// <exception cref="PdfTooDeepException">Reading the file would overflow the stack.</exception>
    public static PdfDocument Open(string path, PdfDocumentOpenMode mode, CancellationToken cancellationToken = default)
    {
        // Held open until PDFsharp has read it, so that it is the checked file that gets opened.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Check(file, cancellationToken);
        return PdfReader.Open(path, mode);
    }

    /// <summary>As <see cref="PdfReader.Open(Stream, PdfDocumentOpenMode, PdfReaderOptions?)"/>, for a PDF in memory.</summary>
    /// <exception cref="PdfTooDeepException">Reading the file would overflow the stack.</exception>
    public static PdfDocument Open(byte[] pdf, PdfDocumentOpenMode mode, CancellationToken cancellationToken = default)
    {
        var stream = new MemoryStream(pdf, writable: false);
        Check(stream, cancellationToken);
        stream.Position = 0;
        return PdfReader.Open(stream, mode);
    }

    private static void Check(Stream pdf, CancellationToken cancellationToken) => Nesting.OnLargeStack(() =>
    {
        var meter = new StackMeter(cancellationToken);
        PdfReference[]? objects = null;
        PdfDictionary? trailer = null;
        try
        {
            (objects, trailer) = Internals.ReadObjects(pdf, meter);
        }
        catch (Exception) when (!meter.Exceeded && !cancellationToken.IsCancellationRequested)
        {
            // Damaged, or not a PDF: PDFsharp stops at the same place when it opens the file, and says why.
        }
        catch (Exception) when (meter.Exceeded)
        {
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (meter.Exceeded) // also when PDFsharp swallowed the exception
            throw new PdfTooDeepException();
        if (objects is null || trailer is null)
            return;
        CheckNesting(objects, trailer, cancellationToken);
        CheckPageTree(objects, trailer, cancellationToken);
    });

    private static void CheckNesting(PdfReference[] objects, PdfDictionary trailer, CancellationToken cancellationToken)
    {
        var pending = new Stack<(PdfItem Item, int Depth)>();
        foreach (var root in objects.Select(o => (PdfItem?)o.Value).Append(trailer))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (root is not null)
                pending.Push((root, 1));
            while (pending.TryPop(out var at))
            {
                if (at.Depth > MaxDepth)
                    throw new PdfTooDeepException();
                IEnumerable<PdfItem?> children = at.Item switch
                {
                    PdfDictionary dictionary => dictionary.Elements.Values,
                    PdfArray array => array.Elements.Select(e => (PdfItem?)e),
                    _ => [],
                };
                foreach (var child in children)
                {
                    if (child is PdfDictionary or PdfArray)
                        pending.Push((child, at.Depth + 1));
                }
            }
        }
    }

    /// <summary>PDFsharp follows /Kids recursively, also when a node is its own descendant.</summary>
    private static void CheckPageTree(PdfReference[] objects, PdfDictionary trailer, CancellationToken cancellationToken)
    {
        // Objects of object streams were referenced before they were known: such a reference has no value of its own.
        var values = new Dictionary<PdfObjectID, PdfObject?>();
        foreach (var reference in objects)
            values.TryAdd(reference.ObjectID, reference.Value);
        PdfItem? Resolve(PdfItem? item) =>
            item is PdfReference reference ? reference.Value ?? values.GetValueOrDefault(reference.ObjectID) : item;

        if (Resolve(trailer.Elements["/Root"]) is not PdfDictionary catalog)
            return;
        var limit = Math.Max(MinPageEntries, 4L * objects.Length);
        var entries = 0L;
        var pending = new Stack<(PdfItem? Item, int Depth)>();
        pending.Push((catalog.Elements["/Pages"], 1));
        while (pending.TryPop(out var at))
        {
            if (at.Depth > MaxDepth)
                throw new PdfTooDeepException();
            if (Resolve(at.Item) is not PdfDictionary node || Resolve(node.Elements["/Kids"]) is not PdfArray kids)
                continue;
            cancellationToken.ThrowIfCancellationRequested();
            entries += kids.Elements.Count;
            if (entries > limit)
                throw new PdfTooDeepException();
            foreach (var kid in kids.Elements)
                pending.Push((kid, at.Depth + 1));
        }
    }

    /// <summary>Measures the stack in use since it was made, on the thread that made it.</summary>
    private sealed class StackMeter(CancellationToken cancellationToken)
    {
        private readonly long _start = Address();

        /// <summary>True once the limit was passed; from then on every read fails.</summary>
        public bool Exceeded { get; private set; }

        public void Check()
        {
            Exceeded = Exceeded || _start - Address() > MaxStackUse; // the stack grows downwards
            if (Exceeded)
                throw new PdfTooDeepException();
            cancellationToken.ThrowIfCancellationRequested();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long Address()
        {
            byte here = 0;
            return Unsafe.ByteOffset(ref Unsafe.NullRef<byte>(), ref here);
        }
    }

    /// <summary>A stream that has the stack measured each time it is read.</summary>
    private sealed class MeteredStream(Stream inner, StackMeter meter) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override int ReadByte()
        {
            meter.Check();
            return inner.ReadByte();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            meter.Check();
            return inner.Read(buffer, offset, count);
        }

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>The first steps of PDFsharp's PdfReader.OpenFromStream (6.2.4), up to where all objects are read.</summary>
    private static class Internals
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Invoke = Any | BindingFlags.DoNotWrapExceptions;

        private static readonly Assembly Library = typeof(PdfReader).Assembly;
        private static readonly Type Lexer = Library.GetType("PdfSharp.Pdf.IO.Lexer", throwOnError: true)!;
        private static readonly Type Parser = Library.GetType("PdfSharp.Pdf.IO.Parser", throwOnError: true)!;

        private static readonly ConstructorInfo NewLexer = Constructor(Lexer, 2, typeof(Stream));
        private static readonly ConstructorInfo NewDocument = Constructor(typeof(PdfDocument), 1, Lexer);
        private static readonly ConstructorInfo NewParser = Constructor(Parser, 3, typeof(PdfDocument), typeof(PdfReaderOptions));

        private static readonly FieldInfo LexerStream = Field(Lexer, "_pdfStream");
        private static readonly FieldInfo ParserLexer = Field(Parser, "_lexer");
        private static readonly FieldInfo CompressedObjects = Field(Parser, "_objectStreamObjectSources");

        private static readonly PropertyInfo Trailer = Property(typeof(PdfDocument), "Trailer");
        private static readonly PropertyInfo Table = Property(typeof(PdfDocument), "IrefTable");
        private static readonly PropertyInfo UnderConstruction = Property(Table.PropertyType, "IsUnderConstruction");
        private static readonly PropertyInfo AllReferences = Property(Table.PropertyType, "AllReferences");
        private static readonly PropertyInfo ReferenceValue = Property(typeof(PdfReference), "Value");
        private static readonly PropertyInfo Security = Property(typeof(PdfDocument), "SecurityHandler");
        private static readonly PropertyInfo EffectiveSecurity = Property(typeof(PdfDocument), "EffectiveSecurityHandler");

        private static readonly MethodInfo ReadTrailer = Method(Parser, "ReadTrailer", 0);
        private static readonly MethodInfo ReadIndirectObject = Method(Parser, "ReadIndirectObject", 3);
        private static readonly MethodInfo ReadObjectStreams = Method(Parser, "ReadAllObjectStreamsAndTheirReferences", 0);
        private static readonly MethodInfo ReadAllObjects = Method(Parser, "ReadAllIndirectObjects", 0);
        private static readonly MethodInfo PrepareForReading = Method(Security.PropertyType, "PrepareForReading", 0);
        private static readonly MethodInfo ValidatePassword = Method(EffectiveSecurity.PropertyType, "ValidatePassword", 1);

        /// <returns>All objects and the trailer; nothing when the file needs a password (PDFsharp stops there, too).</returns>
        public static (PdfReference[]? Objects, PdfDictionary? Trailer) ReadObjects(Stream pdf, StackMeter meter)
        {
            var lexer = New(NewLexer, new MeteredStream(pdf, meter), null);
            var document = (PdfDocument)New(NewDocument, lexer);
            var table = Table.GetValue(document)!;
            UnderConstruction.SetValue(table, true);
            var parser = New(NewParser, document, new PdfReaderOptions(), null);

            var trailer = (PdfDictionary?)Call(ReadTrailer, parser);
            Trailer.SetValue(document, trailer);
            if (trailer?.Elements["/Encrypt"] is PdfReference encryption)
            {
                var dictionary = (PdfObject)Call(ReadIndirectObject, parser, encryption, null, true)!;
                ReferenceValue.SetValue(encryption, dictionary);
                Call(PrepareForReading, Security.GetValue(document, Invoke, null, null, null)!);
            }
            if (EffectiveSecurity.GetValue(document, Invoke, null, null, null) is { } security
                && (PasswordValidity)Call(ValidatePassword, security, [null])! == PasswordValidity.Invalid)
                return default;

            Call(ReadObjectStreams, parser);
            var wrapped = new HashSet<object>(ReferenceEqualityComparer.Instance);
            foreach (var source in ((IDictionary)CompressedObjects.GetValue(parser)!).Values)
            {
                var compressed = ParserLexer.GetValue(((ITuple)source!)[0])!;
                if (wrapped.Add(compressed))
                    LexerStream.SetValue(compressed, new MeteredStream((Stream)LexerStream.GetValue(compressed)!, meter));
            }
            Call(ReadAllObjects, parser);
            return ((PdfReference[])AllReferences.GetValue(table)!, trailer);
        }

        private static object New(ConstructorInfo constructor, params object?[] arguments) =>
            constructor.Invoke(Invoke, null, arguments, null);

        private static object? Call(MethodInfo method, object target, params object?[] arguments) =>
            method.Invoke(target, Invoke, null, arguments, null);

        private static ConstructorInfo Constructor(Type type, int count, params Type[] first) =>
            type.GetConstructors(Any).Single(c => c.GetParameters() is var p && p.Length == count
                && p.Take(first.Length).Select(x => x.ParameterType).SequenceEqual(first));

        private static MethodInfo Method(Type type, string name, int count) =>
            type.GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == count);

        private static FieldInfo Field(Type type, string name) =>
            type.GetField(name, Any) ?? throw new MissingFieldException(type.FullName, name);

        private static PropertyInfo Property(Type type, string name) =>
            type.GetProperty(name, Any) ?? throw new MissingMemberException(type.FullName, name);
    }
}
