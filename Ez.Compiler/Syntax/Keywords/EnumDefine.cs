namespace Ez;

public class EnumValueDefine : DataDefine
{
	public EnumValueDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token nameToken,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		null,
		null,
		nameToken,
		null,
		attributes,
		null
	)
	{ }

	public override bool hasMemoryAddress() { return false; }

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.typeDefine = this.ownDefine as TypeDefine;
		if (this.typeDefine == null) throw new Compiler.Error($"Failed to resolve EnumValueDefine: Onwer is not a TypeDefine - {this.nameToken.toError()}");

		this.typeName = this.typeDefine.getTypeName();
		if (this.typeName == null) throw new Compiler.Error($"Failed to resolve EnumValueDefine: TypeName is null - {this.nameToken.toError()}");
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{ }
}