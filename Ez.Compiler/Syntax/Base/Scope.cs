using System;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class Scope
	{
		public Node context;
		public List<Node> nodes;
		public List<UseDefinition> useDefinitions;
		public List<DefDefinition> defDefinitions;
		public List<VarDefinition> varDefinitions;
		public List<InitDefinition> initDefinitions;
		public List<FuncDefinition> funcDefinitions;
		public List<StructDefinition> structDefinitions;
		public List<ObjectDefinition> objectDefinitions;

		public Scope(Node context)
		{
			this.context = context;
			this.nodes = new List<Node>();
			this.useDefinitions = new List<UseDefinition>();
			this.defDefinitions = new List<DefDefinition>();
			this.varDefinitions = new List<VarDefinition>();
			this.initDefinitions = new List<InitDefinition>();
			this.funcDefinitions = new List<FuncDefinition>();
			this.structDefinitions = new List<StructDefinition>();
			this.objectDefinitions = new List<ObjectDefinition>();
		}

		public void parse(ref Parser parser)
		{
			while (!parser.isComplete())
			{
				switch (parser.token.kind)
				{
					case TokenKind.UseKeyword: parseUseDefinition(ref parser); break;
					case TokenKind.DefKeyword: parseDefDefinition(ref parser); break;
					case TokenKind.VarKeyword: parseVarDefinition(ref parser); break;
					case TokenKind.InitKeyword: parseInitDefinition(ref parser); break;
					case TokenKind.FuncKeyword: parseFuncDefinition(ref parser); break;
					case TokenKind.StructKeyword: parseStructDefinition(ref parser); break;
					case TokenKind.ObjectKeyword: parseObjectDefinition(ref parser); break;

					case TokenKind.IfStatement: parseIfStatement(ref parser); break;
					case TokenKind.ElseStatement: parseElseStatement(ref parser); break;
					case TokenKind.ForStatement: parseForStatement(ref parser); break;
					case TokenKind.ReturnStatement: parseReturnStatement(ref parser); break;

					//case TokenKind.EqualOperator: throw new Exception("TODO: Parse `=`");
					//case TokenKind.NotEqualOperator: throw new Exception("TODO: Parse `!=`");

					//case TokenKind.PlusOperator: throw new Exception("TODO: Parse `+`");
					//case TokenKind.MinusOperator: throw new Exception("TODO: Parse `-`");
					//case TokenKind.MultiplyOperator: throw new Exception("TODO: Parse `*`");
					//case TokenKind.DivideOperator: throw new Exception("TODO: Parse `/`");

					//case TokenKind.PlusEqualOperator: throw new Exception("TODO: Parse `+=`");
					//case TokenKind.MinusEqualOperator: throw new Exception("TODO: Parse `-=`");
					//case TokenKind.MultiplyEqualOperator: throw new Exception("TODO: Parse `*=`");
					//case TokenKind.DivideEqualOperator: throw new Exception("TODO: Parse `/=`");

					//case TokenKind.LessThanOperator: throw new Exception("TODO: Parse `<`");
					//case TokenKind.GreaterThanOperator: throw new Exception("TODO: Parse `>`");

					//case TokenKind.LessThanOrEqualOperator: throw new Exception("TODO: Parse `<=`");
					//case TokenKind.GreaterThanOrEqualOperator: throw new Exception("TODO: Parse `>=`");

					case TokenKind.Name:
					case TokenKind.TypeName:
					case TokenKind.MeKeyword:
						nodes.Add(context.parseExpression(ref parser));
						break;

					case TokenKind.BraceEnd:
						parser.readNextToken();
						return;

					default:
						Console.WriteLine($"Unexpected Token in Scope: {parser.token.kind}");
						parser.readNextToken();
						break;
				}
			}
		}

		// --- Declarations --- //

		private void parseUseDefinition(ref Parser parser)
		{
			var useDefinition = new UseDefinition(context);
			useDefinition.parse(ref parser);
			useDefinitions.Add(useDefinition);
			nodes.Add(useDefinition);
		}

		private void parseDefDefinition(ref Parser parser)
		{
			var defDefinition = new DefDefinition(context);
			defDefinition.parse(ref parser);
			defDefinitions.Add(defDefinition);
			nodes.Add(defDefinition);
		}

		private void parseVarDefinition(ref Parser parser)
		{
			var varDefinition = new VarDefinition(context);
			varDefinition.parse(ref parser);
			varDefinitions.Add(varDefinition);
			nodes.Add(varDefinition);
		}

		// --- Definitions --- //

		private void parseInitDefinition(ref Parser parser)
		{
			var initDefinition = new InitDefinition(context, null); // TODO: Pass `me` node.
			initDefinition.parse(ref parser);
			initDefinitions.Add(initDefinition);
			nodes.Add(initDefinition);
		}

		private void parseFuncDefinition(ref Parser parser)
		{
			var funcDefinition = new FuncDefinition(context, null); // TODO: Pass `me` node.
			funcDefinition.parse(ref parser);
			funcDefinitions.Add(funcDefinition);
			nodes.Add(funcDefinition);
		}

		private void parseStructDefinition(ref Parser parser)
		{
			var structDefinition = new StructDefinition(context);
			structDefinition.parse(ref parser);
			structDefinitions.Add(structDefinition);
			nodes.Add(structDefinition);
		}

		private void parseObjectDefinition(ref Parser parser)
		{
			var objectDefinition = new ObjectDefinition(context);
			objectDefinition.parse(ref parser);
			objectDefinitions.Add(objectDefinition);
			nodes.Add(objectDefinition);
		}

		// --- Statements --- //

		private void parseIfStatement(ref Parser parser)
		{
			var ifAction = new IfStatement(context);
			ifAction.parse(ref parser);
			nodes.Add(ifAction);
		}

		private void parseElseStatement(ref Parser parser)
		{
			var elseAction = new ElseStatement(context);
			elseAction.parse(ref parser);
			nodes.Add(elseAction);
		}

		private void parseForStatement(ref Parser parser)
		{
			var forAction = new ForStatement(context);
			forAction.parse(ref parser);
			nodes.Add(forAction);
		}

		private void parseReturnStatement(ref Parser parser)
		{
			var returnAction = new ReturnStatement(context);
			returnAction.parse(ref parser);
			nodes.Add(returnAction);
		}

		// ---

		public void print(int indentation)
		{
			Console.WriteLine("{");

			var subIndentation = indentation + 1;
			foreach (var node in nodes)
			{
				for (int i = 0; i < subIndentation; ++i) Console.Write("  ");

				node.print(subIndentation);

				if (node is FuncCall || node is Identifier || node is Operator) Console.WriteLine();
			}

			for (int i = 0; i < indentation; ++i) Console.Write("  ");
			Console.WriteLine("}");
		}

		// ---

		public void resolve()
		{
			// Definitions
			foreach (var structDef in structDefinitions) structDef.resolve();
			foreach (var objectDef in objectDefinitions) objectDef.resolve();
			foreach (var initDef in initDefinitions) initDef.resolve();
			foreach (var funcDef in funcDefinitions) funcDef.resolve();

			// Declarations
			foreach (var defDef in defDefinitions) defDef.resolve();
			foreach (var varDef in varDefinitions) varDef.resolve();

			// Expressions
			foreach (var node in nodes)
			{
				if (!(node is Definition)) node.resolve();
			}
		}
	}
}
