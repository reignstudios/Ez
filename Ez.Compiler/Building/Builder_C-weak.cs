namespace Ez;

using System.IO;

public partial class Builder_C
{
	// NOTE: These `EzWeak` variables are a HACK and need to be replaced in the future with properly resovled sub-structure of `genID`, however
	// for that we'll need more generic type restriction features and possible other casting features added. So this is the "working solution" for now.

	private const string EzWeak_Type = "EzWeak"; // NOTE: Renamed to `EzWeak2` to temporarily avoid conflicts with `Ez.Weak` type in standard lib.
	private const string EzWeak_genID_Type = "uintptr_t"; // HACK: Must match `Object`/`Entity` type's `genID` field size.
	private const string EzWeak_initCall = EzWeak_Type;
	private const string EzWeak_genIDCall = "EzWeak_genID";
	private const string EzWeak_isValidCall = "EzWeak_isValid";
	private const string EzWeak_isEqualCall = "EzWeak_isEqual";
	private const string EzWeak_checkedPtrCall = "EzWeak_checkedPtr";

	private static void writeEzWeakHeader(StreamWriter writer)
	{
		// HACK: Write standard C headers.
		// TODO: Fix the `use @extern("...")` so we don't need this.
		//writer.WriteLine("#include <stdlib.h>");
		//writer.WriteLine("#include <stdint.h>");
		//writer.WriteLine("#include <string.h>");

		writer.WriteLine($"struct {EzWeak_Type} {{ void *ptr; {EzWeak_genID_Type} genID; }};");
		//writer.WriteLine($"static inline {EzWeak_genID_Type} {EzWeak_genIDCall}(const void *ptr) {{ {EzWeak_genID_Type} id; memcpy(&id, ptr, sizeof id); return id; }}");
		writer.WriteLine($"static inline {EzWeak_genID_Type} {EzWeak_genIDCall}(const void *ptr) {{ return *({EzWeak_genID_Type}*)ptr; }}");
		writer.WriteLine($"static inline struct {EzWeak_Type} {EzWeak_initCall}(void *ptr) {{ return (struct {EzWeak_Type}){{ ptr, ptr ? {EzWeak_genIDCall}(ptr) : 0 }}; }}");
		writer.WriteLine($"static inline int {EzWeak_isValidCall}(struct {EzWeak_Type} ref) {{ return ref.ptr && {EzWeak_genIDCall}(ref.ptr) == ref.genID; }}");
		writer.WriteLine($"static inline int {EzWeak_isEqualCall}(struct {EzWeak_Type} a, struct {EzWeak_Type} b) {{ return a.ptr == b.ptr && a.genID == b.genID; }}");
		//writer.WriteLine($"static inline void *{EzWeak_checkedPtrCall}(struct {EzWeak_Type} ref) {{ if (!{EzWeak_isValidCall}(ref)) abort(); return ref.ptr; }}");
		writer.WriteLine($"static inline void *{EzWeak_checkedPtrCall}(struct {EzWeak_Type} ref) {{ return ref.ptr; }}");
	}

	private void writeWeakPointer(StreamWriter writer, Node node, DefineContext context)
	{
		writer.Write("((");
		this.writeTypeName(writer, node.getTypeName()!, DefineContext.Generic);
		writer.Write("*)");
		writer.Write(EzWeak_checkedPtrCall);
		writer.Write('(');
		this.writeNode(writer, node, context);
		writer.Write("))");
	}

	private bool writeWeakConversion(StreamWriter writer, Node node, TypeName? target, DefineContext context, bool global = false)
	{
		var source = this.resolveActiveTypeName(node.getTypeName());
		if (target?.isWeak() == true)
		{
			if (isNil(node))
			{
				writer.Write(global ? "{0}" : $"(struct {EzWeak_Type}){{0}}");
			}
			else if (source?.isWeak() == true)
			{
				this.writeNode(writer, node, context);
			}
			else
			{
				writer.Write(EzWeak_initCall);
				writer.Write('(');
				this.writeNode(writer, node, context);
				writer.Write(')');
			}

			return true;
		}

		if (source?.isWeak() != true)
		{
			return false;
		}

		this.writeWeakPointer(writer, node, context);
		return true;
	}
}