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
using System.Runtime.ExceptionServices;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using TsuFiles.Engines.Hwp.Hwpx;

namespace TsuFiles.Engines.Pdf;

/// <summary>The PDF nests objects or pages deeper than PDFsharp can read without overflowing the stack, or refers to itself.</summary>
internal sealed class PdfTooDeepException()
    : InvalidOperationException("The PDF is damaged or was made to crash programs: its objects or pages are nested too deeply or refer to themselves.");

/// <summary>The only way to PDFsharp's <see cref="PdfReader"/> for a PDF that TsuFiles did not make itself.</summary>
internal static class PdfSharpGuard
{
    /// <summary>Arrays and dictionaries directly inside each other at most, and levels of the page tree; real files use a few.</summary>
    public const int MaxDepth = 256;

    /// <summary>Stack the parser may use: more than <see cref="MaxDepth"/> levels need.</summary>
    private const long MaxStackUse = 256 * 1024;

    /// <summary>Entries of the page tree always allowed; a tree that lists the same nodes over and over grows without end.</summary>
    private const int MinPageEntries = 100_000;

    /// <summary>
    /// Stack of the thread that reads the file. Far more than <see cref="MaxStackUse"/>: PDFsharp catches and throws again
    /// at each level of a chain of /Length objects, which takes tens of kilobytes a level that the meter can't see.
    /// </summary>
    private const int ReaderStack = 64 * 1024 * 1024;

    /// <summary>As <see cref="PdfReader.Open(string, PdfDocumentOpenMode, PdfReaderOptions?)"/>.</summary>
    /// <exception cref="PdfTooDeepException">Reading the file would overflow the stack or never end.</exception>
    public static PdfDocument Open(string path, PdfDocumentOpenMode mode, CancellationToken cancellationToken = default)
    {
        // Held open until PDFsharp has read it, so that it is the checked file that gets opened.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Open(file, () => PdfReader.Open(path, mode), cancellationToken);
    }

    /// <summary>As <see cref="PdfReader.Open(Stream, PdfDocumentOpenMode, PdfReaderOptions?)"/>, for a PDF in memory.</summary>
    /// <exception cref="PdfTooDeepException">Reading the file would overflow the stack or never end.</exception>
    public static PdfDocument Open(byte[] pdf, PdfDocumentOpenMode mode, CancellationToken cancellationToken = default) =>
        Open(new MemoryStream(pdf, writable: false), () => PdfReader.Open(new MemoryStream(pdf, writable: false), mode), cancellationToken);

    private static PdfDocument Open(Stream pdf, Func<PdfDocument> open, CancellationToken cancellationToken) => Nesting.OnLargeStack(() =>
    {
        var failed = Check(pdf, cancellationToken);
        var document = open();
        if (failed is null)
            return document;
        // What stopped the look normally stops PDFsharp, too, with the better message; a file not fully looked at is not used.
        document.Dispose();
        ExceptionDispatchInfo.Throw(failed);
        return document;
    }, ReaderStack);

    /// <returns>Why the file could not be read to its end, or null when it was and is fine.</returns>
    private static Exception? Check(Stream pdf, CancellationToken cancellationToken)
    {
        var meter = new StackMeter(cancellationToken);
        Exception? failed = null;
        PdfReference[] objects = [];
        List<PdfDictionary> trailers = [];
        try
        {
            (objects, trailers) = Internals.ReadObjects(pdf, meter);
        }
        catch (Exception ex)
        {
            failed = ex;
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (meter.Exceeded) // also when PDFsharp swallowed the exception
            throw new PdfTooDeepException();
        if (failed is not null)
            return failed;
        CheckNesting(objects, trailers, cancellationToken);
        CheckPageTree(objects, trailers, cancellationToken);
        return null;
    }

    private static void CheckNesting(PdfReference[] objects, List<PdfDictionary> trailers, CancellationToken cancellationToken)
    {
        var pending = new Stack<(PdfItem Item, int Depth)>();
        foreach (var root in objects.Select(o => (PdfItem?)o.Value).Concat(trailers))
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
    private static void CheckPageTree(PdfReference[] objects, List<PdfDictionary> trailers, CancellationToken cancellationToken)
    {
        // Objects of object streams were referenced before they were known: such a reference has no value of its own.
        var values = new Dictionary<PdfObjectID, PdfObject?>();
        foreach (var reference in objects)
            values.TryAdd(reference.ObjectID, reference.Value);
        PdfItem? Resolve(PdfItem? item) =>
            item is PdfReference reference ? reference.Value ?? values.GetValueOrDefault(reference.ObjectID) : item;

        var limit = Math.Max(MinPageEntries, 4L * objects.Length);
        var entries = 0L;
        var pending = new Stack<(PdfItem? Item, int Depth)>();
        // An older trailer's /Root can take the place of the newest one's (PdfTrailer.Finish), so all of them count.
        foreach (var catalog in trailers.Select(t => Resolve(t.Elements["/Root"])).OfType<PdfDictionary>().Distinct())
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

        private long _read;

        /// <summary>Bytes that may still be read in all; PDFsharp follows the /Prev of trailers for ever when they form a loop.</summary>
        public long MaxRead { get; set; } = long.MaxValue;

        /// <summary>True once a limit was passed; from then on every read fails.</summary>
        public bool Exceeded { get; private set; }

        public void Check(int bytes)
        {
            _read += bytes;
            Exceeded = Exceeded || _start - Address() > MaxStackUse || _read > MaxRead; // the stack grows downwards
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
            meter.Check(1);
            return inner.ReadByte();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            meter.Check(count);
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
        private static readonly PropertyInfo PreviousTrailer = Property(Trailer.PropertyType, "PreviousTrailer");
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

        /// <returns>All objects and the trailers, newest first; nothing when the file needs a password (PDFsharp stops there, too).</returns>
        public static (PdfReference[] Objects, List<PdfDictionary> Trailers) ReadObjects(Stream pdf, StackMeter meter)
        {
            var lexer = New(NewLexer, new MeteredStream(pdf, meter), null);
            var document = (PdfDocument)New(NewDocument, lexer);
            var table = Table.GetValue(document)!;
            UnderConstruction.SetValue(table, true);
            var parser = New(NewParser, document, new PdfReaderOptions(), null);
            // Objects of object streams are read from PDFsharp's own streams, some of them while others are still being loaded.
            CompressedObjects.SetValue(parser, Activator.CreateInstance(CompressedObjects.FieldType, new MeterOnLookup(parser, meter)));

            // Each table once, plus a look at every object it lists, is a few times the file's size.
            meter.MaxRead = 64 * pdf.Length + 1024 * 1024;
            var trailer = (PdfDictionary?)Call(ReadTrailer, parser);
            meter.MaxRead = long.MaxValue;
            Trailer.SetValue(document, trailer);
            if (trailer?.Elements["/Encrypt"] is PdfReference encryption)
            {
                var dictionary = (PdfObject)Call(ReadIndirectObject, parser, encryption, null, true)!;
                ReferenceValue.SetValue(encryption, dictionary);
                Call(PrepareForReading, Security.GetValue(document, Invoke, null, null, null)!);
            }
            if (EffectiveSecurity.GetValue(document, Invoke, null, null, null) is { } security
                && (PasswordValidity)Call(ValidatePassword, security, [null])! == PasswordValidity.Invalid)
                return ([], []);

            Call(ReadObjectStreams, parser);
            Call(ReadAllObjects, parser);

            var trailers = new List<PdfDictionary>();
            for (var next = trailer; next is not null; next = (PdfDictionary?)PreviousTrailer.GetValue(next))
                trailers.Add(next);
            return ((PdfReference[])AllReferences.GetValue(table)!, trailers);
        }

        /// <summary>
        /// The comparer of the parser's table of compressed objects. PDFsharp looks an object up there right before it
        /// reads it, which is when the stream it is read from gets its meter.
        /// </summary>
        private sealed class MeterOnLookup(object parser, StackMeter meter) : IEqualityComparer<PdfObjectID>
        {
            private bool _looking;

            public bool Equals(PdfObjectID x, PdfObjectID y) => x.Equals(y);

            public int GetHashCode(PdfObjectID id)
            {
                if (!_looking)
                {
                    _looking = true;
                    if (((IDictionary)CompressedObjects.GetValue(parser)!)[id] is ITuple source)
                    {
                        var lexer = ParserLexer.GetValue(source[0])!;
                        if (LexerStream.GetValue(lexer) is Stream stream and not MeteredStream)
                            LexerStream.SetValue(lexer, new MeteredStream(stream, meter));
                    }
                    _looking = false;
                }
                return id.GetHashCode();
            }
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
