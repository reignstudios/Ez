using System.Collections.Generic;
namespace Ez;

// Module aliases and generic modules.
//
// `module Name = Some.Path` is a second name for a module: a lookup of the alias answers with the module it names.
//
// `module Name<T> { }` is kept as source. Each distinct list of arguments makes one ordinary module from it
// (`Resources<Mesh>`), in which `T` is the argument. Those modules are made after parsing and before any name is
// resolved, so every pass after that sees a module like any other. A name written with arguments is found where
// the parser read it, which is why the parser notes each one.
internal static class ModuleBinding
{
	// A name written with arguments, `Name<Args>`, and where it was read.
	internal struct Site
	{
		internal TypeName name;
		internal Module? module;
		internal CodeScope? scope;
	}

	internal static readonly List<Site> sites = new();
	internal static readonly HashSet<string> templateNames = new();
	private static readonly List<Module> aliases = new();
	private static readonly List<Module> made = new();
	private static readonly Dictionary<NamedDefine, int> typeIds = new();
	private static int nextSite;
	private static int nextAttached;

	internal static void addAlias(Module alias)
	{
		aliases.Add(alias);
	}

	internal static void addTemplate(Module template)
	{
		templateNames.Add(template.nameToken.toText());
	}

	// Makes the module of every `Name<Args>` read so far. Making one parses its body, which can hold more.
	// True when a module was made.
	internal static bool bindWritten()
	{
		var before = made.Count;
		while (nextSite < sites.Count)
		{
			var site = sites[nextSite++];
			if (site.name.isPrebound || site.name.genericArgs == null) continue;
			if (!templateNames.Contains(site.name.token.toText())) continue;

			if (site.name.pathPrefix == null)
			{
				usedDefine(lookup(site.scope, site.name.token), site.name, site.module, site.scope);
				continue;
			}

			// `Some.Path.Name<Args>`: the path says where the name is looked up.
			var owner = earlyResolve(site.name.pathPrefix, site.module, site.scope) as KeyDefine;
			if (owner?.definition is CodeScope ownerScope)
				usedDefine(ownerScope.findNameDefine(site.name.token, true, null, false), site.name, site.module, site.scope);
		}
		return made.Count != before;
	}

	// The modules made since the last call, so their `impl` blocks can be attached.
	internal static List<Module> takeUnattached()
	{
		var result = new List<Module>();
		while (nextAttached < made.Count) result.Add(made[nextAttached++]);
		return result;
	}

	// Every alias names a module, and every argument fits what its parameter asks for.
	internal static void validate()
	{
		foreach (var alias in aliases) targetOf(alias);

		foreach (var module in made)
		{
			var template = module.templateOf!;
			var arguments = module.bindingArgs!;
			for (int i = 0; i < arguments.Length; ++i)
			{
				arguments[i].resolveStructure(module.bindingModule, module.bindingScope);
				template.typeParameters![i].validateArgument(arguments[i], template, module.bindingToken);
			}
		}
	}

	// The module an alias names. An alias of an alias names what that one names.
	internal static Module targetOf(Module alias)
	{
		if (alias.aliasTarget != null) return alias.aliasTarget;

		var name = alias.nameToken.toText();
		if (alias.isResolvingAlias)
			throw new Compiler.Error($"The module alias `{name}` names itself: {alias.nameToken.toError()}" + Compiler.guide("genericModule"));

		alias.isResolvingAlias = true;
		var found = earlyResolve(alias.aliasNode!, alias.ownModule, alias.ownScope as CodeScope);
		alias.isResolvingAlias = false;

		if (found is not Module target)
		{
			var written = alias.aliasNode!.findTail<TypeName>()?.token.toText();
			if (found == null && alias.aliasNode.findTail<TypeName>() is TypeName missing) ModuleLoader.failIfUnloaded(missing.token);
			throw new Compiler.Error($"`module {name} = ...` names a module, and `{written}` is not one: {alias.nameToken.toError()}" + Compiler.guide("genericModule"));
		}
		if (target.isTemplate)
			throw unbound(alias.aliasNode!.findTail<TypeName>()!, target);

		alias.aliasTarget = target;
		return target;
	}

	// The message for a generic module named where a module is needed.
	internal static Compiler.Error unbound(TypeName name, Module template)
	{
		var text = template.nameToken.toText();
		var first = template.typeParameters![0].nameToken.toText();
		if (name.genericArgs == null)
			return new Compiler.Error($"`{text}` is a generic module, so it is named with its arguments, as in `{text}<Some{first}>`: {name.token.toError()}");
		return new Compiler.Error($"`{text}<...>` cannot be named with its arguments in this place. Give it a name first, as in `module Some{text} = {text}<...>`, and use that name: {name.token.toError()}");
	}

	// ---

	// A name as it is found from `scope`, before any pass has run: the `using` lines on the way out are read first.
	private static NamedDefine? lookup(CodeScope? scope, Token token)
	{
		if (scope == null) return null;

		for (CodeScope? outer = scope; outer != null; outer = outer.owner?.ownScope as CodeScope)
		{
			if (outer.usingDefines == null) continue;
			foreach (var usingDefine in outer.usingDefines)
			{
				if (usingDefine.define == null && !usingDefine.hasAttribute<CAttribute>()) usingDefine.resolveDefinition();
			}
		}

		var found = scope.findNameDefine(token, true, null);
		if (found == null) found = Compiler.findPackageModule(token);
		return found;
	}

	// What a path of UpperCase names stands for (`Some.Path.Name<Args>`), or null when it is not such a path
	// or names nothing.
	internal static NamedDefine? earlyResolve(Node node, Module? module, CodeScope? scope)
	{
		if (node is TypeName name)
		{
			if (name.isPrebound) return name.define;
			return usedDefine(lookup(scope, name.token), name, module, scope);
		}

		if (node is DotOperator { nodeB: TypeName member } dot)
		{
			if (member.isPrebound) return member.define;
			var owner = earlyResolve(dot.nodeA, module, scope) as KeyDefine;
			if (owner?.definition is not CodeScope ownerScope) return null;
			return usedDefine(ownerScope.findNameDefine(member.token, true, null, false), member, module, scope);
		}

		return null;
	}

	// A generic module written with arguments stands for the module those arguments make.
	internal static NamedDefine? usedDefine(NamedDefine? found, TypeName name, Module? module, CodeScope? scope)
	{
		if (found is not Module foundModule || name.genericArgs == null) return found;

		// Inside a module made from a generic one, its name without arguments is that module.
		var template = foundModule.isTemplate ? foundModule : foundModule.templateOf;
		if (template == null) return found;

		return bind(template, name, module, scope);
	}

	private static Module bind(Module template, TypeName name, Module? module, CodeScope? scope)
	{
		var text = template.nameToken.toText();
		var arguments = name.genericArgs!;
		var parameters = template.typeParameters!;
		if (arguments.Length != parameters.Length)
			throw new Compiler.Error($"`{text}` takes {parameters.Length} argument(s), and {arguments.Length} are written: {name.token.toError()}" + Compiler.guide("genericModule"));

		var key = "";
		var label = text;
		var written = text + "<";
		var types = new TypeDefine[arguments.Length];
		for (int i = 0; i < arguments.Length; ++i)
		{
			var node = arguments[i].typeNode;
			var tail = node.findTail<TypeName>();
			if ((node is not TypeName && node is not DotOperator) || tail == null || tail.hasDecorations() || tail.constraintNode != null)
				throw new Compiler.Error($"An argument of the generic module `{text}` is a type, written without marks: {name.token.toError()}" + Compiler.guide("genericModule"));

			var argumentKey = typeKey(node, module, scope, out var type);
			if (type == null)
			{
				ModuleLoader.failIfUnloaded(tail.token);
				throw new Compiler.Error($"`{tail.token.toText()}` names no type, and an argument of the generic module `{text}` is a type: {tail.token.toError()}" + Compiler.guide("genericModule"));
			}
			if (type is GenericDefine)
				throw new Compiler.Error($"`{tail.token.toText()}` is a type parameter, and an argument of the generic module `{text}` is a complete type: {tail.token.toError()}" + Compiler.guide("genericModule"));
			if (type.isGeneric() && tail.genericArgs == null)
				throw new Compiler.Error($"`{tail.token.toText()}` is a generic type, so it is written with its arguments as an argument of `{text}`: {tail.token.toError()}" + Compiler.guide("genericModule"));

			types[i] = type;
			key += argumentKey + ";";
			label += "_" + typeLabel(node);
			if (i != 0) written += ", ";
			written += typeText(node);
		}
		written += ">";

		Module? result = null;
		foreach (var existing in template.bindings)
		{
			if (existing.bindingKey == key) result = existing;
		}
		if (result == null) result = make(template, key, label, written, arguments, types, name, module, scope);

		// From here on the name is an ordinary module name.
		name.define = result;
		name.isPrebound = true;
		name.genericArgs = null;
		return result;
	}

	private static Module make(Module template, string key, string label, string written, Generic[] arguments, TypeDefine[] types, TypeName name, Module? module, CodeScope? scope)
	{
		var parentScope = (CodeScope)template.ownScope!;

		// `Resources_Mesh`, and `Resources_Mesh_2` when that is taken (two types named `Mesh`).
		var unique = label;
		for (int count = 2; isModuleName(parentScope, unique); ++count) unique = label + "_" + count;

		var result = new Module(template.ownPackage, template.ownModule, template.ownDefine, parentScope, template.keyToken, null, Token.TypeName(unique), template.attributes);
		result.templateOf = template;
		result.bindingKey = key;
		result.writtenName = written;
		result.bindingArgs = arguments;
		result.bindingModule = module;
		result.bindingScope = scope;
		result.bindingToken = name.token;
		template.bindings.Add(result);
		made.Add(result);

		if (template.bindings.Count > 200)
			throw new Compiler.Error($"`{template.nameToken.toText()}` is named with more than 200 different lists of arguments. A generic module that names itself with a larger argument each time never ends: {name.token.toError()}" + Compiler.guide("genericModule"));

		var parser = template.templateBody!.Value;
		LocalScope body;
		var outer = result.enterBinding();
		try { body = parser.parseModuleBody(result); }
		finally { Compiler.errorContext = outer; }
		result.setDefinition(body);

		if (result.entryPoint != null)
			throw new Compiler.Error($"A generic module cannot hold the entry point `init main()`: {template.nameToken.toError()}" + Compiler.guide("entryPoint"));

		// Inside, each parameter is its argument, and the module's own name is this module.
		var parameters = template.typeParameters!;
		var bound = new CodeScope.BoundName[parameters.Length + 1];
		bound[0] = new CodeScope.BoundName { name = template.nameToken.toText(), define = result };
		for (int i = 0; i < parameters.Length; ++i)
		{
			NamedDefine define = types[i];
			var node = arguments[i].typeNode;
			if (node.findTail<TypeName>()!.genericArgs != null)
			{
				// `List<Int>`: the parameter is an alias of it, resolved where the argument is written.
				var alias = new TypeDefine(result, result, scope, Token.StructKeyword, null, new TypeName(parameters[i].nameToken, null, null), null, null);
				alias.setDefinition(new Assignment(Token.EqualOperator, node));
				body.insertNode(alias);
				define = alias;
			}
			bound[i + 1] = new CodeScope.BoundName { name = parameters[i].nameToken.toText(), define = define };
		}
		body.boundNames = bound;

		parentScope.addNode(result);
		return result;
	}

	private static bool isModuleName(CodeScope scope, string name)
	{
		if (scope.modules == null) return false;
		foreach (var module in scope.modules)
		{
			if (module.nameToken.isText(name)) return true;
		}
		return false;
	}

	// One text per type, the same for every way of writing that type: an alias counts as the type it names.
	private static string typeKey(Node node, Module? module, CodeScope? scope, out TypeDefine? type)
	{
		type = earlyResolve(node, module, scope) as TypeDefine;
		var tail = node.findTail<TypeName>();
		if (type == null || tail == null) return "";

		if (tail.genericArgs == null && type is not GenericDefine && !type.isGeneric() &&
			type.definition is Assignment { node: TypeName or DotOperator } alias)
		{
			var inner = typeKey(alias.node, type.ownModule, new CodeScope { owner = type }, out var target);
			if (target != null) return inner;
		}

		if (!typeIds.TryGetValue(type, out var id))
		{
			id = typeIds.Count + 1;
			typeIds.Add(type, id);
		}

		var key = "#" + id;
		if (tail.genericArgs != null)
		{
			key += "<";
			foreach (var argument in tail.genericArgs)
			{
				if (argument.typeNode is TypeName or DotOperator) key += typeKey(argument.typeNode, module, scope, out _);
				else key += typeText(argument.typeNode);
				key += ",";
			}
			key += ">";
		}
		return key;
	}

	// `List<Int>` as `List_Int`: a part of the made module's name.
	private static string typeLabel(Node node)
	{
		var tail = node.findTail<TypeName>();
		if (tail == null) return "V";

		var label = tail.token.toText();
		if (tail.genericArgs != null)
		{
			foreach (var argument in tail.genericArgs)
			{
				if (argument.typeNode is TypeName or DotOperator) label += "_" + typeLabel(argument.typeNode);
				else label += "_V";
			}
		}
		return label;
	}

	// A type as it is written, for messages.
	private static string typeText(Node node)
	{
		if (node is DotOperator dot) return typeText(dot.nodeA) + "." + typeText(dot.nodeB);
		if (node is not TypeName name) return node.findSourceToken()?.toText() ?? "?";

		var text = name.token.toText();
		if (name.genericArgs != null)
		{
			text += "<";
			for (int i = 0; i < name.genericArgs.Length; ++i)
			{
				if (i != 0) text += ", ";
				text += typeText(name.genericArgs[i].typeNode);
			}
			text += ">";
		}
		return text;
	}
}
