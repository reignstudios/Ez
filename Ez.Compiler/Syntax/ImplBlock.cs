namespace Ez;

internal sealed class ImplBlock(Token keyword, Module module, CodeScope lexicalScope, Node? target, Node? traitNode, Parser bodyParser) : Node
{
	internal Node[] members = [];
	internal TypeDefine? selfType; // For `impl as Trait { }` written inside a type: that type.
	internal bool hasNoBody; // For `var me.node as Trait { }`: the trait is implemented by what the node declares and by defaults.
	internal static readonly System.Collections.Generic.List<ImplBlock> inTypes = new();

	// The blocks written inside types, once the module-scope ones are attached.
	internal static void attachInTypes()
	{
		// Attaching a trait that declares a node adds the blocks of that node to the list.
		for (int i = 0; i < inTypes.Count; ++i)
		{
			// What is written for a node comes before the defaults of the traits the node takes.
			attachPendingNodes(false);
			inTypes[i].attach();
		}
		inTypes.Clear();
		attachPendingNodes(false);
	}

	// An `impl me.node { }` whose node was not there when it was read: a trait the type takes may declare the node.
	internal struct PendingNode
	{
		internal Parser parser;
		internal Module module;
		internal TypeDefine selfType;
		internal CodeScope scope;
		internal Token keyword;
	}
	internal static readonly System.Collections.Generic.List<PendingNode> pendingNodes = new();

	// Reads each pending `impl me.node { }` again, now that more nodes are there. With `isFinal`, one whose node is
	// still missing is the error.
	internal static void attachPendingNodes(bool isFinal)
	{
		var isChanged = true;
		while (isChanged)
		{
			isChanged = false;
			for (int i = 0; i < pendingNodes.Count; ++i)
			{
				var pending = pendingNodes[i];
				var parser = pending.parser;
				if (!parser.parsePendingNodeImpl(pending.module, pending.selfType, pending.scope, pending.keyword, false)) continue;
				pendingNodes.RemoveAt(i);
				i--;
				isChanged = true;
			}
			// A body read just now may hold a node that takes a trait.
			if (isChanged && isFinal && inTypes.Count != 0) attachInTypes();
		}
		if (isFinal && pendingNodes.Count != 0)
		{
			var pending = pendingNodes[0];
			pendingNodes.Clear();
			var parser = pending.parser;
			parser.parsePendingNodeImpl(pending.module, pending.selfType, pending.scope, pending.keyword, true);
		}
	}

	
	// For `ez find`, which resolves nothing: reads the body now, as a body of `type`, so its definitions are made.
	// `findType` gives the type a name means, or a stand-in when the type is not in the package. Returns the name
	// the `impl` was written with when a stand-in was used, and null otherwise.
	internal string? parseForIndex(System.Func<Token, TypeDefine?> findType, TypeDefine? standIn)
	{
		if (this.hasNoBody) return null;
		var type = this.selfType;
		string? written = null;
		if (type == null)
		{
			var name = target?.findTail<TypeName>();
			if (name == null) return null; // A pending `impl me.node { }`.
			// The nearest type of that name, from the scope the `impl` is written in outwards.
			for (CodeScope? scope = lexicalScope; scope != null && type == null; scope = scope.owner?.ownScope as CodeScope)
			{
				if (scope.typeDefines == null) continue;
				foreach (var candidate in scope.typeDefines)
				{
					if (candidate is not GenericDefine && candidate.definition is CodeScope && candidate.nameToken.isText(name.token)) type = candidate;
				}
			}
			if (type == null) type = findType(name.token);
			if (type == null)
			{
				type = standIn;
				written = name.token.toText();
			}
		}
		if (type == null) return null;
		bodyParser.parseImplBody(module, type);
		return written;
	}

	public override void resolveStructure(Module? module, Scope? scope, Node? context) { }
	private TypeDefine? extendedType; // The type, when it belongs to another module.
	private TraitImpl? traitImpl; // For `impl Type as Trait`.

	public override void resolveStatements(Module? ownModule, Scope? scope, Node? context, Call? caller)
	{
		// The fields of the type are resolved by now, so their types can be declared for this module.
		if (this.extendedType != null) module.addUsedTypeDefine(this.extendedType);
		if (this.traitImpl != null && this.traitImpl.trait.isShaderTrait() && !this.traitImpl.type.nameToken.isText(Module.shaderValueType))
			throw new Compiler.Error($"`{this.traitImpl.trait.nameToken.toText()}` is a kind of shader. A module takes it, as in `module Name {this.traitImpl.trait.nameToken.toText()} {{ ... }}`, and a type does not: {keyword.toError()}" + Compiler.guide("impl"));
		this.traitImpl?.validate();
	}
	
	internal static void attachAll(CodeScope scope)
	{
		foreach (var node in scope.nodes)
		{
			if (node is ImplBlock block)
			{
				block.attach();
			}
			else if (node is Module { definition: CodeScope child })
			{
				attachAll(child);
			}
		}
	}

	// `impl Type as Trait`: the trait, where the `impl` may be written, and one `impl` per pair.
	internal TypeDefine? traitGiver;

	private TraitImpl attachTrait(TypeDefine type)
	{
		// A node that a trait declares names the traits it takes where that trait is.
		if (this.traitGiver != null) traitNode!.resolveStructure(this.traitGiver.ownModule, this.traitGiver.ownScope, null);
		else traitNode!.resolveStructure(module, lexicalScope, null);
		var trait = traitNode.getTypeDefine();
		trait = trait?.getTypeDefine() ?? trait;
		if (trait == null || !trait.isTrait() || traitNode.getTypeName()?.hasDecorations() == true)
			throw new Compiler.Error($"`impl ... as` requires a trait: {keyword.toError()}" + Compiler.guide("impl"));

		var typeName = type.nameToken.toText();
		var traitName = trait.nameToken.toText();

		if (type.isTrait())
			throw new Compiler.Error($"A `trait` cannot implement a trait: {keyword.toError()}" + Compiler.guide("trait"));
		if (trait.isBuiltInTrait())
			throw new Compiler.Error($"Every `{trait.traitCategory?.keyToken.toText()}` implements `{traitName}`, so it is not written: {keyword.toError()}" + Compiler.guide("impl"));

		if (module != type.ownModule && module != trait.ownModule)
			throw new Compiler.Error($"`impl {typeName} as {traitName}` must be written in the module of `{typeName}` (`{type.ownModule?.shownPath()}`) or of `{traitName}` (`{trait.ownModule?.shownPath()}`): {keyword.toError()}" + Compiler.guide("impl"));

		if (type.traitImpls != null)
		{
			foreach (var other in type.traitImpls)
			{
				if (other.trait == trait)
					throw new Compiler.Error($"`{typeName}` already implements `{traitName}` ({other.token.toError()}): {keyword.toError()}" + Compiler.guide("impl"));
			}
		}

		var impl = new TraitImpl(type, trait, module, keyword);
		(type.traitImpls ??= new()).Add(impl);
		return impl;
	}

	// `impl List<Item> { }` and `impl List<Item Equal> { }`: more functions for a generic type, written with its
	// type parameters. A constraint after a parameter is a requirement of the functions in this `impl` only.
	private void attachGeneric(TypeName genericTarget)
	{
		if (genericTarget.hasDecorations())
			throw new Compiler.Error($"`impl` requires an undecorated type: {keyword.toError()}" + Compiler.guide("impl"));
		var type = lexicalScope.findNameDefine(genericTarget.token, true, null) as TypeDefine;
		if (type == null || type is GenericDefine || type.definition is not CodeScope typeScope || type.genericDefines == null)
			throw new Compiler.Error($"`impl {genericTarget.token.toText()}<...>` requires a generic type declaration with a body: {keyword.toError()}" + Compiler.guide("impl"));
		if (traitNode != null)
			throw new Compiler.Error($"A generic type cannot implement a trait yet: {keyword.toError()}" + Compiler.guide("impl"));
		if (type.ownModule != module)
			throw new Compiler.Error($"An `impl` of the generic type `{type.nameToken.toText()}` must be written in its module (`{type.ownModule?.shownPath()}`) for now: {keyword.toError()}" + Compiler.guide("impl"));

		var arguments = genericTarget.genericArgs!;
		var requirements = new System.Collections.Generic.List<FuncDefine.Requirement>();
		var isNamed = arguments.Length == type.genericDefines.Length;
		for (int i = 0; isNamed && i < arguments.Length; ++i)
		{
			var parameter = type.genericDefines[i];
			if (arguments[i].typeNode is not TypeName written || written.genericArgs != null || written.hasDecorations() || !written.token.isText(parameter.nameToken))
			{
				isNamed = false;
				break;
			}
			if (written.constraintNode == null) continue;
			written.constraintNode.resolveStructure(module, lexicalScope, null);
			var trait = written.constraintNode.getTypeDefine();
			trait = trait?.getTypeDefine() ?? trait;
			if (trait == null || !trait.isTrait() || written.constraintNode.getTypeName()?.hasDecorations() == true)
				throw new Compiler.Error($"What an `impl` requires of `{parameter.nameToken.toText()}` must be a trait: {written.token.toError()}" + Compiler.guide("impl"));
			requirements.Add(new FuncDefine.Requirement(parameter, trait));
		}
		if (!isNamed)
			throw new Compiler.Error($"An `impl` of a generic type names its type parameters as the type declares them, as in `impl {type.nameToken.toText()}<{type.genericDefines[0].nameToken.toText()}> {{ }}`: {keyword.toError()}" + Compiler.guide("impl"));

		var body = bodyParser.parseImplBody(module, type);
		foreach (var node in body.nodes)
		{
			if (node is not FuncDefine { keyToken.kind: Token.Kind.FuncKeyword or Token.Kind.IterKeyword } function)
				throw new Compiler.Error($"An `impl` of a generic type holds functions only: {keyword.toError()}" + Compiler.guide("impl"));
			if (requirements.Count != 0)
			{
				function.requirements = requirements.ToArray();
				FuncDefine.withRequirements.Add(function);
			}
			function.ownScope = typeScope;
			typeScope.addNode(function);
		}
	}

	private void attach()
	{
		for (CodeScope? scope = lexicalScope; scope != null; scope = scope.owner?.ownScope as CodeScope)
		{
			if (scope.usingDefines != null)
			{
				foreach (var usingDefine in scope.usingDefines)
				{
					if (!usingDefine.hasAttribute<CAttribute>()) usingDefine.resolveDefinition();
				}
			}
		}
		
		if (target is TypeName { genericArgs: not null } genericTarget)
		{
			this.attachGeneric(genericTarget);
			return;
		}

		target?.resolveStructure(module, lexicalScope, null);
		var found = this.selfType ?? target?.getTypeDefine();

		if (found is not TypeDefine { definition: CodeScope typeScope } type || type is GenericDefine)
			throw new Compiler.Error($"`impl` requires a concrete type declaration with a body: {keyword.toError()}" + Compiler.guide("impl"));
		
		if (type.isGeneric() || target?.getTypeName()?.hasDecorations() == true)
			throw new Compiler.Error($"`impl` requires an undecorated, non-generic type: {keyword.toError()}" + Compiler.guide("impl"));
		
		bool sameModule = type.ownModule == module;
		if (!sameModule) this.extendedType = type;

		if (traitNode != null) this.traitImpl = this.attachTrait(type);
		
		Node[] bodyNodes = [];
		if (!this.hasNoBody) bodyNodes = bodyParser.parseImplBody(module, type).nodes;
		if (!sameModule) this.members = bodyNodes;
		
		foreach (var node in bodyNodes)
		{
			if (node is ImplBlock) continue; // `impl me.node { }` and `def me.name = me.path`: already attached.
			if (node is TypeDefine { nodeHost: not null } nodeType)
			{
				// A node declared by a field of this `impl`.
				if (!sameModule) throw new Compiler.Error($"An `impl` cannot add a node outside the type's module: {nodeType.nameToken.toError()}" + Compiler.guide("impl"));
				nodeType.ownScope = typeScope;
				typeScope.addNode(nodeType);
				continue;
			}
			if (node is VarDefine field && field.isMember() && !sameModule)
				throw new Compiler.Error($"An `impl` cannot add an instance field outside the type's module: {field.nameToken.toError()}" + Compiler.guide("impl"));
			
			if (node is not VarDefine && node is not FuncDefine)
				throw new Compiler.Error($"Only fields, globals, constants, and functions are allowed in `impl`: {keyword.toError()}" + Compiler.guide("impl"));

			if (this.traitImpl != null)
			{
				if (node is not FuncDefine { keyToken.kind: Token.Kind.FuncKeyword, meToken: not null } written)
					throw new Compiler.Error($"An `impl ... as {this.traitImpl.trait.nameToken.toText()}` holds the member functions of the trait only: {((NamedDefine)node).nameToken.toError()}" + Compiler.guide("impl"));
				this.traitImpl.written.Add(written);
			}
			
			// A conversion (`init(value T) @autoInit`) is the one constructor another module may add.
			if (!sameModule && node is FuncDefine function && function.keyToken.kind is Token.Kind.InitKeyword or Token.Kind.FiniKeyword &&
				!(function.keyToken.kind == Token.Kind.InitKeyword && function.hasAttribute<AutoInitAttribute>()))
				throw new Compiler.Error($"`init` and `fini` must be declared in the type's module, except an `init` marked `@autoInit`: {function.keyToken.toError()}" + Compiler.guide("init"));

			var namedNode = (NamedDefine)node;
			namedNode.ownScope = typeScope;
			
			if (!sameModule) namedNode.extensionScope = lexicalScope;
			
			typeScope.addNode(node);
		}

		if (this.traitImpl != null) this.addDefaults(type, typeScope, sameModule);
	}

	// A function of the trait that has a default body, and that neither this `impl` nor the type writes,
	// becomes a function of the type: the body is parsed again with `me` as the type.
	private void addDefaults(TypeDefine type, CodeScope typeScope, bool sameModule)
	{
		var impl = this.traitImpl!;
		foreach (var declared in impl.trait.traitFields)
		{
			var fieldName = declared.name.toText();
			if (this.selfType == null)
				throw new Compiler.Error($"`{impl.trait.nameToken.toText()}` declares the field `{fieldName}`, so a type takes it where the type is declared: `impl as {impl.trait.nameToken.toText()} {{ }}` inside the type, or `var me.node as {impl.trait.nameToken.toText()} {{ }}` for a node: {keyword.toError()}" + Compiler.guide("impl"));
			if (typeScope.varDefines != null)
			{
				foreach (var own in typeScope.varDefines)
				{
					if (own.nameToken.isText(declared.name))
						throw new Compiler.Error($"`{type.nameToken.toText()}` declares `{fieldName}` ({own.nameToken.toError()}), and `{impl.trait.nameToken.toText()}` gives it a field of that name ({declared.name.toError()}): {keyword.toError()}" + Compiler.guide("impl"));
				}
			}
			var fieldParser = declared.parser;
			var field = (NamedDefine)fieldParser.parseTraitField(module, type, typeScope, impl.trait);
			field.ownScope = typeScope;
			typeScope.addNode(field);
		}
		if (impl.trait.definition is not CodeScope { funcDefines: not null } traitScope) return;
		foreach (var declared in traitScope.funcDefines)
		{
			if (declared.defaultBody == null) continue;
			var isWritten = false;
			if (typeScope.funcDefines != null)
			{
				foreach (var own in typeScope.funcDefines)
				{
					if (own.meToken != null && own.nameToken.isText(declared.nameToken)) isWritten = true;
				}
			}
			if (isWritten) continue;

			var parser = declared.defaultBody.Value;
			var copy = parser.parseDefaultFunction(module, type, typeScope);
			copy.isTraitDefault = true;
			copy.traitScope = impl.trait.ownScope as CodeScope;
			impl.written.Add(copy);
			copy.ownScope = typeScope;
			if (!sameModule) copy.extensionScope = lexicalScope;
			typeScope.addNode(copy);
		}
	}
}

// Who sees a member that an `impl` in another module added to a type.
// The member is found through the type from inside the extending module and its child modules, from a scope
// that says `using` that module (or a module inside it), and through a receiver path that names it.
internal static class ExtensionAccess
{
	// The scope the name being resolved is written in, and the receiver it is looked up through.
	// Null outside a name lookup, where every member is found.
	private static Scope? origin;
	private static Node? receiver;
	private static bool active;

	internal struct Saved
	{
		internal Scope? origin;
		internal Node? receiver;
		internal bool active;
	}

	internal static Saved enter(Scope? originScope, Node? receiverNode)
	{
		var saved = new Saved { origin = origin, receiver = receiver, active = active };
		origin = originScope;
		receiver = receiverNode;
		active = originScope != null;
		return saved;
	}

	internal static void leave(Saved saved)
	{
		origin = saved.origin;
		receiver = saved.receiver;
		active = saved.active;
	}

	// True when `module` is `outer` or is nested inside it.
	private static bool isInside(Module? module, Module outer)
	{
		while (module != null)
		{
			if (module == outer) return true;
			module = module.ownModule;
		}
		return false;
	}

	private static bool namesModule(Node? node, Module extender)
	{
		if (node == null) return false;
		node = TakeAction.unwrapParentheses(node);
		if (node is DotOperator dot) return namesModule(dot.nodeA, extender) || namesModule(dot.nodeB, extender);
		if (node is Bracket bracket) return namesModule(bracket.node, extender);
		if (node is Name { define: Module module }) return isInside(module, extender);
		return false;
	}

	internal static bool allows(NamedDefine member)
	{
		if (!active || member.extensionScope == null) return true;
		var extender = member.ownModule;
		if (extender == null) return true;

		for (Scope? scope = origin; scope != null; )
		{
			// 1. Written inside the extending module or one of its children.
			if (scope.owner is Module module && isInside(module, extender)) return true;

			// 2. `using` the extending module, or a module inside it, which sees what its parents see.
			if (scope is CodeScope code && code.usingDefines != null)
			{
				foreach (var usingDefine in code.usingDefines)
				{
					if (usingDefine.define is Module used && isInside(used, extender)) return true;
				}
			}

			// The body of an extension continues in the scope its `impl` was written in.
			if (scope.owner is NamedDefine { extensionScope: not null } extension)
			{
				scope = extension.extensionScope;
				continue;
			}
			scope = scope.owner?.ownScope;
		}

		// 3. The receiver is written as a path through the extending module.
		return namesModule(receiver, extender);
	}

	internal static string describe(Token nameToken, TypeDefine? type)
	{
		if (type?.definition is not CodeScope scope) return "";
		NamedDefine? hidden = null;
		if (scope.funcDefines != null)
			foreach (var function in scope.funcDefines)
				if (function.extensionScope != null && function.nameToken.isText(nameToken)) hidden = function;
		if (hidden == null && scope.varDefines != null)
			foreach (var variable in scope.varDefines)
				if (variable.extensionScope != null && variable.nameToken.isText(nameToken)) hidden = variable;
		if (hidden?.ownModule == null) return "";
		var path = hidden.ownModule.textPath();
		return $". `{nameToken.toText()}` is an extension of `{type.nameToken.toText()}` written in module `{path}`: add `using {path}`, or reach the value through a path that names `{path}`.";
	}
}
