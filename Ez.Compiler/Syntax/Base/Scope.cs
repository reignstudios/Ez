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

		public void Parse(in string code, ref Parser parser)
		{
			while (!parser.IsComplete(code))
			{
				switch (parser.token.kind)
				{
					case TokenKind.UseKeyword: ParseUseDefinition(code, ref parser); break;
					case TokenKind.DefKeyword: ParseDefDefinition(code, ref parser); break;
					case TokenKind.VarKeyword: ParseVarDefinition(code, ref parser); break;
					case TokenKind.InitKeyword: ParseInitDefinition(code, ref parser); break;
					case TokenKind.FuncKeyword: ParseFuncDefinition(code, ref parser); break;
					case TokenKind.StructKeyword: ParseStructDefinition(code, ref parser); break;
					case TokenKind.ObjectKeyword: ParseObjectDefinition(code, ref parser); break;

					case TokenKind.IfStatement: ParseIfStatement(code, ref parser); break;
					case TokenKind.ElseStatement: ParseElseStatement(code, ref parser); break;
					case TokenKind.ForStatement: ParseForStatement(code, ref parser); break;
					case TokenKind.ReturnStatement: ParseReturnStatement(code, ref parser); break;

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
						//ParseExpression(context, code, ref parser);
						nodes.Add(context.ParseExpression(code, ref parser));
						break;

					case TokenKind.BraceEnd:
						parser.ReadNextToken(code);
						return;

					default:
						Console.WriteLine($"Unexpected Token in Scope: {parser.token.kind}");
						parser.ReadNextToken(code);
						break;
				}
			}
		}

		public void Print(int indentation)
		{
			Console.WriteLine("{");

			var subIndentation = indentation + 1;
			foreach (var node in nodes)
			{
				for (int i = 0; i < subIndentation; ++i) Console.Write("  ");

				node.Print(subIndentation);

				if (node is FuncCall || node is Identifier || node is Operator) Console.WriteLine();
			}

			for (int i = 0; i < indentation; ++i) Console.Write("  ");
			Console.WriteLine("}");
		}

		// ---

		private void ParseUseDefinition(in string code, ref Parser parser)
		{
			var useDefinition = new UseDefinition(context, useDefinitions.Count);
			useDefinition.Parse(code, ref parser);
			useDefinitions.Add(useDefinition);
			nodes.Add(useDefinition);
		}

		private void ParseDefDefinition(in string code, ref Parser parser)
		{
			var defDefinition = new DefDefinition(context, defDefinitions.Count);
			defDefinition.Parse(code, ref parser);
			defDefinitions.Add(defDefinition);
			nodes.Add(defDefinition);
		}

		private void ParseVarDefinition(in string code, ref Parser parser)
		{
			var varDefinition = new VarDefinition(context, varDefinitions.Count);
			varDefinition.Parse(code, ref parser);
			varDefinitions.Add(varDefinition);
			nodes.Add(varDefinition);
		}

		private void ParseInitDefinition(in string code, ref Parser parser)
		{
			var initDefinition = new InitDefinition(context, initDefinitions.Count, null); // TODO: Pass `me` node.
			initDefinition.Parse(code, ref parser);
			initDefinitions.Add(initDefinition);
			nodes.Add(initDefinition);
		}

		private void ParseFuncDefinition(in string code, ref Parser parser)
		{
			var funcDefinition = new FuncDefinition(context, funcDefinitions.Count, null); // TODO: Pass `me` node.
			funcDefinition.Parse(code, ref parser);
			funcDefinitions.Add(funcDefinition);
			nodes.Add(funcDefinition);
		}

		private void ParseStructDefinition(in string code, ref Parser parser)
		{
			var structDefinition = new StructDefinition(context, structDefinitions.Count);
			structDefinition.Parse(code, ref parser);
			structDefinitions.Add(structDefinition);
			nodes.Add(structDefinition);
		}

		private void ParseObjectDefinition(in string code, ref Parser parser)
		{
			var objectDefinition = new ObjectDefinition(context, objectDefinitions.Count);
			objectDefinition.Parse(code, ref parser);
			objectDefinitions.Add(objectDefinition);
			nodes.Add(objectDefinition);
		}

		// ---

		private void ParseIfStatement(in string code, ref Parser parser)
		{
			var ifAction = new IfStatement(context);
			ifAction.Parse(code, ref parser);
			nodes.Add(ifAction);
		}

		private void ParseElseStatement(in string code, ref Parser parser)
		{
			var elseAction = new ElseStatement(context);
			elseAction.Parse(code, ref parser);
			nodes.Add(elseAction);
		}

		private void ParseForStatement(in string code, ref Parser parser)
		{
			var forAction = new ForStatement(context);
			forAction.Parse(code, ref parser);
			nodes.Add(forAction);
		}

		private void ParseReturnStatement(in string code, ref Parser parser)
		{
			var returnAction = new ReturnStatement(context);
			returnAction.Parse(code, ref parser);
			nodes.Add(returnAction);
		}

		// ---

		//private void ParseExpression(in string code, ref Parser parser)
		//{
		//	var wordPath = context.ParseWordPath(code, ref parser);
		//	if (parser.token.kind == TokenKind.ParameterStart)
		//	{
		//		var funcCall = new FuncCall(context, wordPath);
		//		nodes.Add(funcCall);
		//	}
		//	else
		//	{
		//		var indentifier = new Identifier(context, wordPath);
		//		nodes.Add(indentifier);
		//	}
		//}
	}
}
