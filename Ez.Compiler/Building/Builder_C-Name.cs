namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeName(StreamWriter writer, Name name)
	{
		if (name.define is ParamDefine { isSpecializationParameter: true } parameterDefine &&
			this.activeValueFunction?.parameters != null && this.activeFunctionValues != null)
		{
			int index = 0;
			foreach (var item in this.activeValueFunction.parameters)
			{
				if (!item.isSpecializationParameter) continue;
				if (item == parameterDefine)
				{
					this.writeSpecializationValue(writer, this.activeFunctionValues[index]);
					return;
				}
				
				++index;
			}
		}
		if (name.define is GenericDefine { valueType: not null } parameter)
		{
			if (this.activeGenericTypeDefine != parameter.ownDefine || this.activeGenerics == null)
				throw new Compiler.Error($"Missing prepared value parameter: {name.token.toError()}");
			
			this.writeSpecializationValue(writer, this.activeGenerics.arguments[parameter.index]);
			return;
		}

		if (name.implicitInitializer != null)
		{
			this.writeCall(writer, name.implicitInitializer, DefineContext.Function);
			return;
		}

		if (name.define == null)
		{
			throw new Compiler.Error($"Name's define is null: {name.token.toError()}");
		}

		if (name.isMe)
		{
			if (this.iteratorExpansion is { } expansion && name.define == expansion.function.ownDefine)
			{
				writer.Write($"ez_iter_{expansion.id}_me");
				return;
			}
			writer.Write(this.inlineInitializer ? "(*me)" : "me");
			return;
		}

		var externAttr = name.define.getAttribute<ExternAttribute>();
		if (externAttr != null)
		{
			this.writeExtern(writer, externAttr);
			return;
		}

		if (name.define is VarDefine nameVarDefine)
		{
			if (nameVarDefine.isDef())
			{
				if (nameVarDefine.assignment != null)
				{
					writer.Write('(');
					this.writeNode(writer, nameVarDefine.assignment.node, DefineContext.Function);
					writer.Write(')');
				}
				else
				{
					throw new Compiler.Error($"Def constant has no assignment or extern: {name.token.toError()}");
				}
			}
			else if (!nameVarDefine.isGlobal())
			{
				this.writeLocalName(writer, nameVarDefine);
			}
			else
			{
				this.writePath(writer, nameVarDefine);
			}
		}
		else if (name.define is ParamDefine nameParamDefine)
		{
			this.writeIteratorPrefix(writer, nameParamDefine);
			writer.Write('_');
			this.writeToken(writer, name.define.nameToken);
		}
		else if (name.define is EnumValueDefine enumValueDef)
		{
			this.writePath(writer, enumValueDef);
		}
		else if (name.define is FuncDefine nameFuncDefine)
		{
			this.writePath(writer, nameFuncDefine);
		}
		else if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.meToken == null)
		{
			if (name.define is TypeDefine nameTypeDef)
			{
				this.writeTypeStart(writer, nameTypeDef);
			}
			else
			{
				this.writePath(writer, nameKeyDefine);
			}
		}
		else
		{
			throw new Compiler.Error($"Name's define is unknown: {name.token.toError()}");
		}
	}

	private void writeLocalName(StreamWriter writer, VarDefine local)
	{
		this.writeIteratorPrefix(writer, local);

		// An exit can clean up both a local and an outer binding it shadows.
		//if (local.hasScopeExitCleanup) writer.Write($"ez_local_{local.nameToken.last}_");
		//else writer.Write('_');
		writer.Write('_');

		this.writeToken(writer, local.nameToken);
	}
	private void writeSpecializationValue(StreamWriter writer, Generic argument)
	{
		writer.Write('(');
		if (argument.value is { kind: Token.Kind.Int32 } integer)
			writeIntegerConstant(writer, System.Numerics.BigInteger.Parse(integer.canonical, System.Globalization.CultureInfo.InvariantCulture));
		else
			this.writeNode(writer, argument.typeNode, DefineContext.Function);
		writer.Write(')');
	}
}
