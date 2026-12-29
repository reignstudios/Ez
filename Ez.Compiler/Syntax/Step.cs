namespace Ez;

// `step name` in the body of a function names a part of it that is written elsewhere in the type's module:
// `step init.name { ... }` in the type or in an `impl` of it. The body is read as statements of the function
// at the place of the `step`, so it may do what the function may there: an `init` step assigns fields that have
// no default, and they count as assigned. Nothing calls a step, and one that is not written costs nothing.
//
// A function is parsed before the `impl` blocks are attached, so a `step` is first a `StepPoint` in the
// function's scope. Once every `impl` is attached, each point is replaced by the statements of its body.
internal sealed class StepPoint : Node
{
	internal Token keyToken;
	internal Token nameToken;
	internal bool isOptional;
	internal Module? module;
	internal FuncDefine function = null!;
	internal CodeScope scope = null!;

	internal sealed class Body
	{
		internal Token keyToken;
		internal Token functionToken;
		internal Token nameToken;
		internal Module? module;
		internal TypeDefine type = null!;
		internal Parser parser; // At the `{` of the body.
		internal bool isUsed;
	}

	internal static readonly System.Collections.Generic.List<StepPoint> points = new();
	internal static readonly System.Collections.Generic.List<Body> bodies = new();

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		throw new Compiler.Error($"A `step` is written in the body of a function of a type: {this.keyToken.toError()}" + Compiler.guide("step"));
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		throw new Compiler.Error($"A `step` is written in the body of a function of a type: {this.keyToken.toError()}" + Compiler.guide("step"));
	}

	// The name a body uses for the function: `init` for an `init` without a name, and the name otherwise.
	private static bool isFunction(FuncDefine function, Token functionToken)
	{
		if (functionToken.kind == Token.Kind.InitKeyword)
			return function.keyToken.kind == Token.Kind.InitKeyword && function.nameToken.kind != Token.Kind.LowerCaseWord;
		return function.nameToken.kind == Token.Kind.LowerCaseWord && function.nameToken.isText(functionToken);
	}

	// Puts each body in the place of its `step`. Called once every `impl` block is attached.
	internal static void fillAll()
	{
		for (int i = 0; i < bodies.Count; ++i)
		{
			for (int j = 0; j < i; ++j)
			{
				if (bodies[j].type == bodies[i].type && bodies[j].functionToken.isText(bodies[i].functionToken) && bodies[j].nameToken.isText(bodies[i].nameToken))
					throw new Compiler.Error($"The step `{bodies[i].functionToken.toText()}.{bodies[i].nameToken.toText()}` of `{bodies[i].type.nameToken.toText()}` is written twice ({bodies[j].nameToken.toError()}): {bodies[i].nameToken.toError()}" + Compiler.guide("step"));
			}
		}

		foreach (var point in points)
		{
			var type = point.function.ownDefine as TypeDefine;
			if (type == null || point.function.meToken == null && point.function.keyToken.kind != Token.Kind.InitKeyword)
				throw new Compiler.Error($"A `step` is written in an `init` or a member function of a type: {point.keyToken.toError()}" + Compiler.guide("step"));
			if (point.scope != point.function.definition)
				throw new Compiler.Error($"A `step` is written at the top of the function's body, not inside a branch or a loop: {point.keyToken.toError()}" + Compiler.guide("step"));

			foreach (var other in points)
			{
				if (other == point) break;
				if (other.function == point.function && other.nameToken.isText(point.nameToken))
					throw new Compiler.Error($"The step `{point.nameToken.toText()}` is named twice in this function ({other.nameToken.toError()}): {point.nameToken.toError()}" + Compiler.guide("step"));
			}

			Body? found = null;
			foreach (var body in bodies)
			{
				if (body.type == type && isFunction(point.function, body.functionToken) && body.nameToken.isText(point.nameToken)) found = body;
			}

			var statements = new System.Collections.Generic.List<Node>();
			if (found != null)
			{
				found.isUsed = true;

				// The body does not see the locals of the function: the two are written apart, and neither
				// should depend on a name the other chose.
				var locals = new System.Collections.Generic.HashSet<string>();
				if (point.scope.varDefines != null)
				{
					foreach (var local in point.scope.varDefines)
					{
						if (!local.nameToken.isText("me")) locals.Add(local.nameToken.toText());
					}
				}
				var scan = found.parser;
				scan.checkStepBody(locals, found.nameToken);

				var parser = found.parser;
				statements = parser.parseStepStatements(found.module, point.function, point.scope);
			}
			else if (!point.isOptional)
			{
				var functionName = point.function.keyToken.kind == Token.Kind.InitKeyword ? "init" : point.function.nameToken.toText();
				throw new Compiler.Error($"The step `{point.nameToken.toText()}` is not written. Write `step {functionName}.{point.nameToken.toText()} {{ ... }}` in `{type.nameToken.toText()}` or in an `impl` of it, or mark the step `@optional`: {point.nameToken.toError()}" + Compiler.guide("step"));
			}
			point.scope.replaceNode(point, statements);
		}

		foreach (var body in bodies)
		{
			if (!body.isUsed)
				throw new Compiler.Error($"`{body.type.nameToken.toText()}` has no step `{body.nameToken.toText()}` in `{body.functionToken.toText()}`: {body.nameToken.toError()}" + Compiler.guide("step"));
		}

		points.Clear();
		bodies.Clear();
	}
}
