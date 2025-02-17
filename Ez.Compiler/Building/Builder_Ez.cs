namespace Ez;

using System;
using System.IO;

public class Builder_Ez : Builder
{
	public Builder_Ez(StreamWriter writer) : base(writer)
	{ }

	// ---

	public override void printComment(string comment, int tabCount)
	{
		Console.WriteLine();
		this.printTabs(tabCount);
		Console.Write("# ");
		Console.Write(comment);
	}

	// ---

	public override void printDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment) this.printAssignment(assignment);
		//else if (definition is LocalScope localScope) this.printLocalScope(localScope, tabCount);
		//else if (definition is SourceScope sourceScope) this.printSourceScope(sourceScope, tabCount);
		else if (definition is Scope scope) this.printScope(scope, tabCount);
	}

	public override void printAssignment(Assignment assignment)
	{
		Console.Write(" = ");
		this.printNode(assignment.node);
	}

	public override void printScope(Scope scope, int tabCount)
	{
		if (scope.nodes.Count > 0)
		{
			Console.Write(" {");
			this.printScopeNodes(scope, tabCount);
			Console.WriteLine();
			this.printTabs(tabCount);
			Console.Write('}');
		}
		else
		{
			Console.Write(" {}");
		}
	}

	// ---

	public override void printModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.printSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.printComment(source.name, tabCount);
			}
		}

		Console.WriteLine();
		this.printTabs(tabCount);
		Console.Write("the ");
		//if (module.meToken != null) Console.Write("me.");
		module.nameToken.write();

		if (module.definition != null)
		{
			this.printDefinition(module.definition, tabCount);
		}
	}

	public override void printTypeDefine(TypeDefine typeDef, int tabCount)
	{
		Console.Write("type ");

		if (typeDef.meToken != null) Console.Write("me.");
		typeDef.nameToken.write();

		if (typeDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(typeDef.typeName);
		}

		if (typeDef.definition != null)
		{
			this.printDefinition(typeDef.definition, tabCount);
		}
	}

	public override void printFuncDefine(FuncDefine funcDef, int tabCount)
	{
		Console.Write("func ");

		if (funcDef.meToken != null) Console.Write("me.");
		funcDef.nameToken.write();

		Console.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printParameter(funcDef.parameters[i]);
			}
		}
		Console.Write(')');

		if (funcDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(funcDef.typeName);
		}

		if (funcDef.definition != null)
		{
			this.printDefinition(funcDef.definition, tabCount);
		}
	}

	public override void printVarDefine(VarDefine varDef, int tabCount)
	{
		Console.Write("var ");

		if (varDef.meToken != null) Console.Write("me.");
		varDef.nameToken.write();

		if (varDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(varDef.typeName);
		}

		if (varDef.definition != null)
		{
			this.printDefinition(varDef.definition, tabCount);
		}
	}

	public override void printParameter(Parameter parameter)
	{
		parameter.nameToken.write();

		if (parameter.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(parameter.typeName);
		}
	}

	public override void printName(Name name)
	{
		if (name.token.kind == Token.Kind.MeKeyword)
		{
			Console.Write("me");
			return;
		}

		if (name.define != null)
		{
			//if (name is TypeName)
			//{
			//	name.define.writePath('_');
			//}
			//else
			{
				name.define.nameToken.write();
			}
		}
		else
		{
			Console.Write('`');
			name.token.write();
			Console.Write('`');
		}
	}

	public override void printTypeName(TypeName typeName)
	{
		this.printName(typeName);

		if (typeName.generics != null)
		{
			Console.Write('[');
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printTypeName(typeName.generics[i]);
			}
			Console.Write(']');
		}

		if (typeName.typeMarkToken != null)
		{
			switch (typeName.typeMarkToken?.kind)
			{
				case Token.Kind.MultiplyOperator: Console.Write("*"); break;
				case Token.Kind.QuestionMark: Console.Write("?"); break;
				case Token.Kind.ExclamationMark: Console.Write("!"); break;
			}
		}
	}

	public override void printCall(Call call)
	{
		this.printName(call);

		Console.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printNode(call.arguments[i]);
			}
		}
		Console.Write(')');
	}

	public override void printOperator(Operator oper)
	{
		this.printNode(oper.nodeA);

		Console.Write(' ');
		oper.token.write();
		Console.Write(' ');

		this.printNode(oper.nodeB);
	}

	public override void printLiteral(Literal literal)
	{
		literal.token.write();
	}

	public override void printIfAction(IfAction ifAction, int tabCount)
	{
		Console.Write("if ");

		if (ifAction.condition != null)
		{
			this.printNode(ifAction.condition);
		}

		//this.printLocalScope(ifAction.definition, tabCount);
		this.printScope(ifAction.definition, tabCount);
	}

	public override void printElseAction(ElseAction elseAction, int tabCount)
	{
		Console.Write("else ");

		if (elseAction.condition != null)
		{
			this.printNode(elseAction.condition);
		}

		//this.printLocalScope(elseAction.definition, tabCount);
		this.printScope(elseAction.definition, tabCount);
	}
}
