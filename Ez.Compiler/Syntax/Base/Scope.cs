using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class Scope
	{
		public HasScope context;
		public List<Node> nodes;
		public List<UseDefinition> useDefinitions;
		public List<DefDefinition> defDefinitions;
		public List<VarDefinition> varDefinitions;
		public List<InitDefinition> initDefinitions;
		public List<FuncDefinition> funcDefinitions;
		public List<StructDefinition> structDefinitions;
		public List<ObjectDefinition> objectDefinitions;

		public Scope(HasScope context)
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
						nodes.Add(parser.parseExpression(context));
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
			var useDefinition = new UseDefinition(this.context);
			useDefinition.parse(ref parser);
			this.useDefinitions.Add(useDefinition);
			this.nodes.Add(useDefinition);
		}

		private void parseDefDefinition(ref Parser parser)
		{
			var defDefinition = new DefDefinition(this.context);
			defDefinition.parse(ref parser);
			this.defDefinitions.Add(defDefinition);
			this.nodes.Add(defDefinition);
		}

		private void parseVarDefinition(ref Parser parser)
		{
			var varDefinition = new VarDefinition(this.context);
			varDefinition.parse(ref parser);
			this.varDefinitions.Add(varDefinition);
			this.nodes.Add(varDefinition);
		}

		// --- Definitions --- //

		private void parseInitDefinition(ref Parser parser)
		{
			var initDefinition = new InitDefinition(this.context, null); // TODO: Pass `me` node.
			initDefinition.parse(ref parser);
			this.initDefinitions.Add(initDefinition);
			this.nodes.Add(initDefinition);
		}

		private void parseFuncDefinition(ref Parser parser)
		{
			var funcDefinition = new FuncDefinition(this.context, null); // TODO: Pass `me` node.
			funcDefinition.parse(ref parser);
			this.funcDefinitions.Add(funcDefinition);
			this.nodes.Add(funcDefinition);
		}

		private void parseStructDefinition(ref Parser parser)
		{
			var structDefinition = new StructDefinition(this.context);
			structDefinition.parse(ref parser);
			this.structDefinitions.Add(structDefinition);
			this.nodes.Add(structDefinition);
		}

		private void parseObjectDefinition(ref Parser parser)
		{
			var objectDefinition = new ObjectDefinition(this.context);
			objectDefinition.parse(ref parser);
			this.objectDefinitions.Add(objectDefinition);
			this.nodes.Add(objectDefinition);
		}

		// --- Statements --- //

		private void parseIfStatement(ref Parser parser)
		{
			var ifAction = new IfStatement(this.context);
			ifAction.parse(ref parser);
			this.nodes.Add(ifAction);
		}

		private void parseElseStatement(ref Parser parser)
		{
			var elseAction = new ElseStatement(this.context);
			elseAction.parse(ref parser);
			this.nodes.Add(elseAction);
		}

		private void parseForStatement(ref Parser parser)
		{
			var forAction = new ForStatement(this.context);
			forAction.parse(ref parser);
			this.nodes.Add(forAction);
		}

		private void parseReturnStatement(ref Parser parser)
		{
			var returnAction = new ReturnStatement(this.context);
			returnAction.parse(ref parser);
			this.nodes.Add(returnAction);
		}

		// ---

		public void print(int indentation)
		{
			Console.WriteLine("{");

			var subIndentation = indentation + 1;
			foreach (var node in this.nodes)
			{
				for (int i = 0; i < subIndentation; ++i) Console.Write("  ");

				node.print(subIndentation);

				if (node is FuncCall || node is Identifier || node is Operator) Console.WriteLine();
			}

			for (int i = 0; i < indentation; ++i) Console.Write("  ");
			Console.WriteLine("}");
		}

		// ---

		public void resolveTypeDefinitions()
		{
			foreach (var structDef in this.structDefinitions) structDef.resolveTypeDefinitions();
			foreach (var objectDef in this.objectDefinitions) objectDef.resolveTypeDefinitions();
		}

		public void resolveFuncDefinitions()
		{
			foreach (var initDef in this.initDefinitions) initDef.resolveFuncDefinitions();
			foreach (var funcDef in this.funcDefinitions) funcDef.resolveFuncDefinitions();
		}

		public void resolveVarDefinitions()
		{
			foreach (var defDef in this.defDefinitions) defDef.resolveVarDefinitions();
			foreach (var varDef in this.varDefinitions) varDef.resolveVarDefinitions();
		}

		public void resolveAllStatements()
		{
			foreach (var node in nodes)
			{
				//if (!(node is Definition))
				node.resolveExpressions();
			}
		}

		// ---

		public Module findModule()
		{
			var c = context;
			while (c != null)
			{
				if (c is Module m) return m;

				c = context.context;
			}

			throw new Exception("Failed to find module");
		}

		//public TypeDefinition findTypeDefinition(Word typeName)//, bool lookInOtherModules = true)
		//{
		//	if (typeName.token.kind == TokenKind.Invalid)
		//	{
		//		return null;
		//	}

		//	var typeDef = this.findTypeDefinition(typeName);
		//	if (typeDef != null)
		//	{
		//		return typeDef;
		//	}
		//	else
		//	{
		//		//var typeModule = this.findModule();
		//		//foreach (var module in Module.all)
		//		//{
		//		//	if (module == typeModule) continue;

		//		//	typeDef = module.scope.findTypeDefinition(typeName);
		//		//	if (typeDef != null) return typeDef;
		//		//}
		//	}
			
		//	throw new Exception($"Failed to find type `{typeName}`");
		//}

		public Definition findDefinition(Word word, bool seachUseDefs = true)
		{
			var c = context;
			while (c != null)
			{
				if (word.token.kind == TokenKind.TypeName)
				{

					// Look through structs.
					foreach (var structDef in c.scope.structDefinitions)
					{
						if (structDef.name.text == word.text)
						{
							return structDef;
						}
					}

					// Look through objects.
					foreach (var objectDef in c.scope.objectDefinitions)
					{
						if (objectDef.name.text == word.text)
						{
							return objectDef;
						}
					}
				}
				else if (word.token.kind == TokenKind.TypeName)
				{
					// Look through variables.
					foreach (var varDef in c.scope.varDefinitions)
					{
						if (varDef.name.text == word.text)
						{
							return varDef;
						}
					}

					// Look through functions.
					foreach (var funcDef in c.scope.funcDefinitions)
					{
						if (funcDef.name.text == word.text)
						{
							return funcDef;
						}
					}
				}

				// Look through used modules.
				if (seachUseDefs)
				{
					foreach (var useDef in c.scope.useDefinitions)
					{
						var defNode = useDef.pathModule.scope.findDefinition(word, false);
						if (defNode != null) return defNode;
					}
				}

				// Otherwise go up a context.
				c = c.context;
			}

			return null;
			//throw new Exception($"Failed to find defintion: {word}");
		}

		public TypeDefinition findTypeDefinition(Word typeName, bool seachUseDefs = true)
		{
			var c = context;
			while (c != null)
			{
				// Look through structs.
				foreach (var structDef in c.scope.structDefinitions)
				{
					if (structDef.name.text == typeName.text)
					{
						return structDef;
					}
				}

				// Look through objects.
				foreach (var objectDef in c.scope.objectDefinitions)
				{
					if (objectDef.name.text == typeName.text)
					{
						return objectDef;
					}
				}

				// Look through used modules.
				if (seachUseDefs)
				{
					foreach (var useDef in c.scope.useDefinitions)
					{
						var typeDef = useDef.pathModule.scope.findTypeDefinition(typeName, false);
						if (typeDef != null) return typeDef;
					}
				}

				// Otherwise go up a context.
				c = c.context;
			}

			throw new Exception($"Failed to find type defintion: {typeName}");
		}

		public FuncDefinition findFuncDefinition(Word word)
		{
			foreach (var funcDef in funcDefinitions)
			{
				if (string.Equals(funcDef.name.text, word.text))
				{
					return funcDef;
				}
			}

			return null;
		}

		public FuncDefinition findFuncDefinition(WordPath funcPath)
		{
			Word firstWord = funcPath.words[0];
			Node firstNode = findNodeInContext(firstWord, this.context);
			
			throw new Exception($"Failed to find function definition: {funcPath}");
		}

		private static Node findNodeInContext(Word word, HasScope context)
		{
			Node result = null;
			if (word.token.kind == TokenKind.TypeName)
			{
				result = context.scope.findTypeDefinition(word);
			}
			else if (word.token.kind == TokenKind.Name)
			{
				result = context.scope.findFuncDefinition(word);
			}

			return result;
		}
	}
}
