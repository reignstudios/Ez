namespace Ez;

using System.Linq;

// ---

public abstract class Definition
{
	public abstract void injectPreResolve(Module? ownModule, CodeScope? ownScope);
	public abstract void injectPostResolve(Module? ownModule, CodeScope? ownScope);

	public abstract void resolveStructure(Module? ownModule, Scope? ownScope);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope);
}

public class Assignment : Definition
{
	public Token equalToken;
	public Node node;

	public Assignment(Token equalToken, Node node)
	{
		this.equalToken = equalToken;
		this.node = node;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope) { node.injectPreResolve(ownModule, ownScope, null); }
	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope) { node.injectPostResolve(ownModule, ownScope, null); }

	public override void resolveStructure(Module? ownModule, Scope? ownScope) { node.resolveStructure(ownModule, ownScope, null); }
	public override void resolveStatements(Module? ownModule, Scope? ownScope) { node.resolveStatements(ownModule, ownScope, null, null); }
}

public abstract class Scope : Definition
{
	public ScopedNode? owner; // !
	public Node[] nodes;

	public Scope()
	{
		this.nodes = new Node[0];
	}

	// The function whose body holds this scope, or null at module or type level.
	internal FuncDefine? findEnclosingFunction()
	{
		Scope? scope = this;
		while (scope != null)
		{
			if (scope.owner is FuncDefine function) return function;
			scope = scope.owner?.ownScope;
		}
		return null;
	}

	// True inside a function, constructor or finalizer marked `@unsafe`.
	internal bool isUnsafeCode()
	{
		var function = this.findEnclosingFunction();
		return function != null && function.hasAttribute<UnsafeAttribute>();
	}
}

public class CodeScope : Scope
{
	public Module[]? modules; // [!]
	public TypeDefine[]? typeDefines; // [!]
	public FuncDefine[]? funcDefines; // [!]
	public VarDefine[]? varDefines; // [!]
	public UsingDefine[]? usingDefines; // [!]
	internal VarDefine[]? scopeExitFrees;

	// In a module made from a generic one: what its type parameters, and its own name, stand for.
	internal struct BoundName
	{
		internal string name;
		internal NamedDefine define;
	}
	internal BoundName[]? boundNames;

	public CodeScope() : base()
	{ }

	internal Node[] injectParsedSource(Package package, Module module, KeyDefine owner, SourceFile source, CodeScope? parseScope = null)
	{
		var parser = new Parser(package, source);
		parser.lexModule = module;
		parser.lexScope = parseScope ?? this;
		parser.readNextToken();
		var parsedNodes = new System.Collections.Generic.List<Node>();
		while (!parser.isDone)
		{
			var node = parser.parseNode(module, owner, parseScope ?? this);
			this.addNode(node);
			parsedNodes.Add(node);
		}
		return parsedNodes.ToArray();
	}

	internal Node[] injectTemplate(Package package, Module module, KeyDefine owner, string sourceName, string text)
	{
		var source = new SourceFile(sourceName, text, this as SourceScope ?? new SourceScope());
		return this.injectParsedSource(package, module, owner, source);
	}

	// ---

	public void addNode(Node node)
	{
		this.nodes = this.nodes.Add(node);
		this.tryAddDefine(node);
	}

	// Puts `with` where `old` is, in order.
	internal void replaceNode(Node old, System.Collections.Generic.List<Node> with)
	{
		var result = new Node[this.nodes.Length - 1 + with.Count];
		var at = 0;
		foreach (var node in this.nodes)
		{
			if (node != old) { result[at++] = node;  continue; }
			foreach (var added in with) result[at++] = added;
		}
		this.nodes = result;
		foreach (var added in with) this.tryAddDefine(added);
	}

	public void insertNode(Node node)
	{
		this.nodes = this.nodes.Insert(node);
		this.tryAddDefine(node);
	}

	public void insertNodes(Node[] nodes)
	{
		for (int i = nodes.Length - 1; i >= 0; i--)
		{
			var node = nodes[i];
			this.nodes = this.nodes.Insert(node);
			this.tryAddDefine(node);
		}
	}

	// A module made from files goes before everything else in its parent, in name order,
	// so the order of modules does not depend on the order they were loaded in.
	internal void insertFileModule(Module module)
	{
		var name = module.nameToken.toText();

		var nodeIndex = 0;
		while (nodeIndex < this.nodes.Length &&
			this.nodes[nodeIndex] is Module { filePath: not null } before &&
			ModuleLoader.compareNames(before.nameToken.toText(), name) < 0) nodeIndex++;
		this.nodes = this.nodes.InsertAt(nodeIndex, module);

		if (this.modules == null)
		{
			this.modules = [module];
			return;
		}

		var moduleIndex = 0;
		while (moduleIndex < this.modules.Length &&
			this.modules[moduleIndex].filePath != null &&
			ModuleLoader.compareNames(this.modules[moduleIndex].nameToken.toText(), name) < 0) moduleIndex++;
		this.modules = this.modules.InsertAt(moduleIndex, module);
	}

	private void tryAddDefine(Node node)
	{
		if (node is Module module) this.addModule(module);
		else if (node is TypeDefine typeDef) this.addTypeDefine(typeDef);
		else if (node is FuncDefine funcDef) this.addFuncDefine(funcDef);
		else if (node is VarDefine varDef) this.addVarDefine(varDef);
		else if (node is UsingDefine usingDef) this.addUsingDefine(usingDef);
	}

	private void addModule(Module module) { this.modules = (this.modules == null) ? [module] : this.modules.Add(module); }
	private void addTypeDefine(TypeDefine typeDef) { this.typeDefines = (this.typeDefines == null) ? [typeDef] : this.typeDefines.Add(typeDef); }
	private void addFuncDefine(FuncDefine funcDef) { this.funcDefines = (this.funcDefines == null) ? [funcDef] : this.funcDefines.Add(funcDef); }
	private void addVarDefine(VarDefine varDef) { this.varDefines = (this.varDefines == null) ? [varDef] : this.varDefines.Add(varDef); }
	private void addUsingDefine(UsingDefine usingDef) { this.usingDefines = (this.usingDefines == null) ? [usingDef] : this.usingDefines.Add(usingDef); }

	// ---

	public VarDefine injectVarDefine(Token nameToken, Token typeNameToken, Token[]? typeMarks, Module ownModule, KeyDefine ownDefine, bool isGlobal)
	{
		var typeNode = new TypeName(typeNameToken, null, typeMarks);
		return this.injectVarDefine(nameToken, typeNode, ownModule, ownDefine, isGlobal);
	}

	internal VarDefine injectVarDefine(Token nameToken, Node typeNode, Module ownModule, KeyDefine ownDefine, bool isGlobal)
	{
		var varDefine = new VarDefine(ownModule, ownDefine, this, Token.VarKeyword, (isGlobal ? null : Token.MeKeyword), nameToken, typeNode, null, null);
		varDefine.isCompilerGenerated = true;
		this.addNode(varDefine);
		return varDefine;
	}

	//public Call injectCall(string name, Node[] args, Token? returnTypeNameToken, Token? returnOptionToken, TypeMark[]? returnTypeMarks, bool isGlobal)
	//{
	//	var nameSource = new Source(name);
	//	var nameToken = new Token(nameSource)
	//	{
	//		kind = Token.Kind.LowerCaseWord, // TODO: Detect if name is upper or lower case.
	//		last = name.Length // Need to set last so we can output name.
	//	};
	//	
	//	//TypeName? typeName = null;
	//	//if (returnTypeNameToken != null)
	//	//{
	//	//	typeName = new TypeName((Token)returnTypeNameToken, null, returnOptionToken, returnTypeMarks);
	//	//}
	//	
	//	var openToken = new Token { kind = Token.Kind.OpenParameter };
	//	var closeToken = new Token { kind = Token.Kind.CloseParameter };
	//	
	//	var nameNode = new Name(nameToken);
	//	Node callNode = nameNode;
	//	
	//	if (!isGlobal)
	//	{
	//		var dotToken = new Token { kind = Token.Kind.DotOperator };
	//		var meToken = new Token { kind = Token.Kind.MeKeyword };
	//		
	//		var meNode = new Name(meToken);
	//		var dotNode = new Operator(dotToken, meNode, nameNode);
	//		callNode = dotNode;
	//	}
	//	
	//	var call = new Call(callNode, openToken, closeToken, args);
	//	this.insertNode(call);
	//	
	//	return call;
	//}

	// ---

	public NamedDefine? findMeDefine()
	{
		if (this.owner is FuncDefine funcDefine && funcDefine.keyToken.kind == Token.Kind.InitKeyword)
		{
			if (this.varDefines != null)
			{
				foreach (var varDefine in this.varDefines)
				{
					if (varDefine.nameToken.kind == Token.Kind.MeKeyword)
					{
						return varDefine;
					}
				}
			}
		}

		if (this.owner is TypeDefine typeDefine)
		{
			return typeDefine;
		}

		var ownerScope = this.owner?.ownScope;
		if (ownerScope == null) return null;

		if (ownerScope is CodeScope ownerCodeScope)
		{
			return ownerCodeScope.findMeDefine();
		}

		return null;
	}

	public Module findModule(string moduleName)
	{
		if (this.modules == null)
		{
			throw new Compiler.Error($"ERROR - Failed to find Module: None - {moduleName}");
		}

		foreach (var module in this.modules)
		{
			if (module.nameToken.isText(moduleName))
			{
				return module;
			}
		}

		throw new Compiler.Error($"Failed to find Module: {moduleName}");
	}

	public TypeDefine findTypeDefine(string typeName)
	{
		if (this.typeDefines != null)
		{
			foreach (var typeDefine in this.typeDefines)
			{
				if (typeDefine.nameToken.isText(typeName))
				{
					return typeDefine;
				}
			}
		}

		throw new Compiler.Error($"Failed to find TypeDefine: {typeName}");
	}

	//public FuncDefine findFuncDefine(string funcName, List<Parameter> parameters)
	//{
	//	if (this.funcDefines == null)
	//	{
	//		throw new Compiler.Error($"Failed to find FuncDefine: None - {funcName}");
	//	}
	//	
	//	foreach (var funcDefine in this.funcDefines)
	//	{
	//		if (funcDefine.nameToken.isText(funcName))
	//		{
	//			return funcDefine;
	//		}
	//	}
	//	
	//	throw new Compiler.Error($"Failed to find FuncDefine: {funcName}");
	//}

	public VarDefine findVarDefine(string varName)
	{
		if (this.varDefines == null)
		{
			throw new Compiler.Error($"Failed to find VarDefine: None - {varName}");
		}

		foreach (var varDefine in this.varDefines)
		{
			if (varDefine.nameToken.isText(varName))
			{
				return varDefine;
			}
		}

		throw new Compiler.Error($"Failed to find VarDefine: {varName}");
	}

	public FuncDefine? findOperDefine(Token operToken, TypeDefine typeDef)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(operToken)) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameter(typeDef))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	public FuncDefine? findUniaryOperatorFunDefine(Token operToken, TypeDefine typeDef)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(operToken)) continue;

				// Unary operators have no parameters beyond `me`.
				if (funcDefine.parameters != null && funcDefine.parameters.Length > 0) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameter(typeDef))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	public FuncDefine? findIndexFuncDefine(bool setter)
	{
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				if (setter ? funcDefine.isIndexSetter() : funcDefine.isIndexOperator()) return funcDefine;
			}
		}

		return null;
	}

	public FuncDefine? findOperatorFuncDefine(Token.Kind operatorKind, TypeDefine typeDefA, TypeDefine typeDefB, TypeName? receiverType)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (funcDefine.nameToken.kind != operatorKind || funcDefine.parameters?.Length != 1) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameters(typeDefA, typeDefB, receiverType))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	// For the error of a name that was not found: everything of that name that can be seen from here, whatever
	// its kind and its parameters.
	internal void findNamesake(Token nameToken, System.Collections.Generic.List<NamedDefine> found, System.Collections.Generic.HashSet<CodeScope> seen, bool searchEnclosing)
	{
		if (!seen.Add(this) || seen.Count > 64) return;
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				if (funcDefine.nameToken.isText(nameToken) && !funcDefine.nameToken.isGenerated()) found.Add(funcDefine);
			}
		}
		if (this.varDefines != null)
		{
			foreach (var varDefine in this.varDefines)
			{
				if (varDefine.nameToken.isText(nameToken) && !varDefine.nameToken.isGenerated()) found.Add(varDefine);
			}
		}
		if (this.usingDefines != null && searchEnclosing)
		{
			foreach (var usingDefine in this.usingDefines)
			{
				if (usingDefine.define?.definition is CodeScope usingScope) usingScope.findNamesake(nameToken, found, seen, false);
			}
		}
		if (this.owner is TypeDefine typeDef && typeDef.getBaseDefine()?.definition is CodeScope baseScope)
			baseScope.findNamesake(nameToken, found, seen, false);
		if (!searchEnclosing || this.owner == null) return;
		if (this.owner is Package)
		{
			if (Compiler.ezModule?.definition is CodeScope ezCode) ezCode.findNamesake(nameToken, found, seen, false);
			return;
		}
		if (this.owner.ownScope is CodeScope ownerScope) ownerScope.findNamesake(nameToken, found, seen, true);
	}

	public NamedDefine? findNameDefine(Token nameToken, bool isGlobal, Call? caller, bool searchImportsAndEnclosing = true)
	{
		// An enclosing type can share its name with a sibling module (for example, C.WChar).
		if (isGlobal && searchImportsAndEnclosing && this.owner is TypeDefine self &&
			self.nameToken.isText(nameToken) && self.hasAttribute<IntegerAttribute>())
			return self;

		if (this.boundNames != null)
		{
			foreach (var bound in this.boundNames)
			{
				if (nameToken.isText(bound.name)) return bound.define;
			}
		}

		// Modules
		if (this.modules != null)
		{
			foreach (var module in this.modules)
			{
				if (module.nameToken.isText(nameToken))
				{
					return module.isAlias ? ModuleBinding.targetOf(module) : module;
				}
			}
		}

		// Generic parameters on enclosing TypeDefine
		if (isGlobal && this.owner is TypeDefine ownerTypeDef && ownerTypeDef.genericDefines != null)
		{
			foreach (var genericDefine in ownerTypeDef.genericDefines)
			{
				if (genericDefine.nameToken.isText(nameToken))
				{
					return genericDefine;
				}
			}
		}

		// Types
		if (this.typeDefines != null)
		{
			foreach (var typeDefine in this.typeDefines)
			{
				if (typeDefine.nameToken.isText(nameToken))
				{
					return typeDefine;
				}
			}
		}

		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(nameToken)) continue;
				if (!ExtensionAccess.allows(funcDefine)) continue;

				// Don't match static and member functions.
				if (funcDefine.isGlobal() != isGlobal) continue;
				if (funcDefine.isInitializerDefine && caller != null) continue;

				// Ensure function and call have matching parameters.
				if (caller == null ? funcDefine.isInitializerDefine : funcDefine.hasMatchingParameters(caller))
				{
					return funcDefine;
				}
			}
		}

		// Variables
		if (this.varDefines != null)
		{
			foreach (var varDefine in this.varDefines)
			{
				if (varDefine.nameToken.isText(nameToken) && varDefine.isMember() != isGlobal && ExtensionAccess.allows(varDefine))
				{
					return varDefine;
				}
			}
		}

		// Parameters
		if (this.owner is FuncDefine funcOwner && funcOwner.parameters != null)
		{
			foreach (var parameter in funcOwner.parameters)
			{
				if (parameter.nameToken.isText(nameToken))
				{
					return parameter.typeParameter ?? (NamedDefine)parameter;
				}
			}
		}

		// Used Defines
		if (this.usingDefines != null && searchImportsAndEnclosing)
		{
			foreach (var usingDefine in this.usingDefines)
			{
				if (usingDefine.define != null && usingDefine.define.definition is CodeScope usingScope)
				{
					var result = usingScope.findNameDefine(nameToken, isGlobal, caller, false);
					if (result != null) return result;
				}
			}
		}

		// Look through base type.
		if (this.owner is TypeDefine typeDef)
		{
			var typeBaseDef = typeDef.getBaseDefine();
			if (typeBaseDef != null && typeBaseDef.definition is CodeScope typeBaseScope)
			{
				// A member of the base is reached through a value (`me.name`), as a member of the type itself is.
				var result = typeBaseScope.findNameDefine(nameToken, isGlobal, caller, false);
				if (result != null) return result;
			}
		}

		// Recurse upward if not found here.
		if (isGlobal && searchImportsAndEnclosing)
		{
			if (this.owner == null) return null;
			if (this.owner is Package package)
			{
				// NOTE: Modules outside of the Ez Library will automatically search the Ez module as a final source.
				// This is semantically identical to `using Ez` in every module, but wont conflict with that explicit definition.
				if (package != Compiler.ezPackage)
				{
					if (Compiler.ezModule!.definition is CodeScope ezCode)
					{
						return ezCode.findNameDefine(nameToken, isGlobal, caller);
					}
				}

				return null;
			}

			var ownerScope = this.owner.ownScope;
			// A default body of a trait finds the members of the type that takes it, then what the trait's module sees.
			if (this.owner is NamedDefine { traitScope: not null } given && ownerScope is CodeScope takerScope)
			{
				var found = takerScope.findNameDefine(nameToken, isGlobal, caller, false) ??
					given.traitScope.findNameDefine(nameToken, isGlobal, caller);
				if (found != null) return found;
			}
			if (this.owner is NamedDefine { extensionScope: not null } extension && ownerScope is CodeScope attachedScope)
				return attachedScope.findNameDefine(nameToken, isGlobal, caller, false) ??
					extension.extensionScope.findNameDefine(nameToken, isGlobal, caller);
			if (ownerScope == null) return null;

			if (ownerScope is EnumScope ownerEnumScope) return ownerEnumScope.findNameDefine(nameToken);
			if (ownerScope is CodeScope ownerCodeScope) return ownerCodeScope.findNameDefine(nameToken, isGlobal, caller);
		}

		return null;
	}

	// ---

	public Module? resolveModule(Token nameToken)
	{
		var module = this.modules?.FirstOrDefault(m => m.nameToken.isText(nameToken));
		if (module != null) { return module; }
		else { return this.resolveModule(nameToken); }
	}

	public TypeDefine? resolveTypeDefine(Token nameToken)
	{
		var typeDef = this.typeDefines?.FirstOrDefault(t => t.nameToken.isText(nameToken));
		if (typeDef != null) { return typeDef; }
		else { return this.resolveTypeDefine(nameToken); }
	}

	public FuncDefine? resolveFuncDefine(Token nameToken)
	{
		var funcDef = this.funcDefines?.FirstOrDefault(f => f.nameToken.isText(nameToken));
		if (funcDef != null) { return funcDef; }
		else { return this.resolveFuncDefine(nameToken); }
	}

	public VarDefine? resolveVarDefine(Token nameToken)
	{
		var varDef = this.varDefines?.FirstOrDefault(v => v.nameToken.isText(nameToken));
		if (varDef != null) { return varDef; }
		else { return this.resolveVarDefine(nameToken); }
	}

	// ---

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.injectPreResolve(ownModule, this, null);
		}
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.injectPostResolve(ownModule, this, null);
		}
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		// Resolve using defines first so all other nodes can search through them.
		if (this.usingDefines != null)
		{
			foreach (var usingDefine in this.usingDefines)
			{
				usingDefine.resolveDefinition();
			}
		}

		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.resolveStructure(node is NamedDefine { extensionScope: not null } extension ? extension.ownModule : ownModule, this, null);
		}
		this.validateNumericOverloads();
		this.validateDuplicateFunctions();
	}

	// A function written twice with the same parameters would be one name twice in the generated code.
	private void validateDuplicateFunctions()
	{
		if (this.funcDefines == null) return;
		for (var i = 0; i < this.funcDefines.Length; ++i)
		{
			var first = this.funcDefines[i];
			if (first.nameToken.isGenerated()) continue;
			for (var j = 0; j < i; ++j)
			{
				var second = this.funcDefines[j];
				if (second.nameToken.isGenerated()) continue;
				if (first.keyToken.kind != second.keyToken.kind || (first.meToken == null) != (second.meToken == null)) continue;
				if (!first.nameToken.isText(second.nameToken) || !TypeDefine.hasSameParameters(first, second)) continue;
				throw new Compiler.Error($"`{TraitImpl.describe(first)}` is written twice with the same parameters ({second.nameToken.toError()}). Remove one, or give one other parameters: {first.nameToken.toError()}");
			}
		}
	}

	private void validateNumericOverloads()
	{
		if (this.funcDefines == null) return;
		for (var i = 0; i < this.funcDefines.Length; ++i)
		{
			var first = this.funcDefines[i];
			if (first.parameters == null) continue;
			
			for (var j = 0; j < i; ++j)
			{
				var second = this.funcDefines[j];
				if (second.parameters == null || first.parameters.Length != second.parameters.Length ||
					first.keyToken.kind != second.keyToken.kind || (first.meToken == null) != (second.meToken == null) ||
					!first.nameToken.isText(second.nameToken)) continue;
				
				var differsByNumericType = false;
				var k = 0;
				for (; k < first.parameters.Length; ++k)
				{
					var a = first.parameters[k];
					var b = second.parameters[k];
					if (a.keyToken.kind != b.keyToken.kind) break;
					
					var aType = a.getTypeName();
					var bType = b.getTypeName();
					if (aType == null || bType == null) break;
					if (UsedGenerics.typeNamesMatch(aType, bType)) continue;

					if (a.isSpecializationParameter ||
						b.isSpecializationParameter ||
						aType.hasDecorations() ||
						bType.hasDecorations() ||
						aType.getTypeDefine()?.getTypeDefine()?.isNumeric != true ||
						bType.getTypeDefine()?.getTypeDefine()?.isNumeric != true) break;

					// A `Bool` is not a number: no call takes one for the other, so the pair is distinct.
					if (!BoolRules.sameKind(aType.getTypeDefine()!.getTypeDefine()!, bType.getTypeDefine()!.getTypeDefine()!)) break;

					differsByNumericType = true;
				}
				
				if (k == first.parameters.Length && differsByNumericType)
					throw new Compiler.Error($"Overloads cannot differ only by numeric value parameter types: {first.nameToken.toError()}; previous declaration: {second.nameToken.toError()}");
			}
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		for (int i = 0; i < this.nodes.Length; ++i)
		{
			var node = this.nodes[i];

			// `value[index] = item` calls the index setter of the receiver's type when it declares one.
			if (node is BinaryOperator { token.kind: Token.Kind.EqualOperator, nodeA: Bracket target } assignment)
			{
				var setCall = target.tryMakeIndexSetCall(ownModule, this, assignment.nodeB);
				if (setCall != null)
				{
					node = setCall;
					this.nodes[i] = setCall;
				}
			}

			node.resolveStatements(node is NamedDefine { extensionScope: not null } extension ? extension.ownModule : ownModule, this, null, null);

			if (node is VarDefine { needsHiddenOwner: true } borrower)
			{
				var hidden = borrower.makeHiddenOwner(ownModule, this);
				var withHidden = new Node[this.nodes.Length + 1];
				for (int n = 0; n < i; ++n) withHidden[n] = this.nodes[n];
				withHidden[i] = hidden;
				for (int n = i; n < this.nodes.Length; ++n) withHidden[n + 1] = this.nodes[n];
				this.nodes = withHidden;
				this.varDefines = (this.varDefines == null) ? [hidden] : this.varDefines.Add(hidden);
				++i;
			}
			CopyAction.validateOwningTarget(node, Token.Kind.None);
		}
	}
}

public class EnumScope : Scope
{
	public Token openToken;
	public Token closeToken;
	public EnumValueDefine[]? valueDefines;

	public EnumScope() : base()
	{ }

	public void addValueDefine(EnumValueDefine valueDef)
	{
		this.nodes = this.nodes.Add(valueDef);
		this.valueDefines = (this.valueDefines == null) ? [valueDef] : this.valueDefines.Add(valueDef);
	}

	public NamedDefine? findNameDefine(Token nameToken)
	{
		if (this.valueDefines != null)
		{
			foreach (var value in this.valueDefines)
			{
				if (value.nameToken.isText(nameToken))
				{
					return value;
				}
			}
		}

		return null;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope)
	{
		// NOTE: Enum's can't have structure injection.
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope)
	{
		// NOTE: Enum's can't have structure injection.
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.resolveStructure(ownModule, this, null);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.resolveStatements(ownModule, this, null, null);
		}
	}
}

public class LocalScope : CodeScope
{
	public Token openToken;
	public Token closeToken;

	public LocalScope(/*Token openToken, Token closeToken*/) : base()
	{
		//this.openToken = openToken;
		//this.closeToken = closeToken;
	}
}

public class SourceScope : CodeScope
{
	public SourceFile[] sourceFiles;

	public SourceScope() : base()
	{
		this.sourceFiles = new SourceFile[0];
	}

	public void addSource(SourceFile source)
	{
		this.sourceFiles = this.sourceFiles.Add(source);
	}
}
