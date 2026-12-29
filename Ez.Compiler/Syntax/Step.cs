namespace Ez;

// `step name` in the body of a function names a part of it that is written elsewhere in the module:
// `step me.name { ... }` for an `init`, `step me.function.name { ... }` for a member function and
// `step function.name { ... }` for a function without `me`. The body is read as statements of the function
// at the place of the `step`, so it may do what the function may there: an `init` step assigns fields that have
// no default, and they count as assigned. Nothing calls a step, and one that is not written costs nothing.
//
// A function is parsed before the `impl` blocks are attached, so a `step` is first a `StepPoint` in the
// function's scope. Once every `impl` is attached, each point is replaced by the statements of its body.
internal sealed class StepPoint : Node
{
	internal Token keyToken;
	internal Token nameToken;
	internal bool isRequired;
	internal Module? module;
	internal FuncDefine function = null!;
	internal CodeScope scope = null!;

	internal sealed class Body
	{
		internal Token keyToken;
		internal Token? meToken; // `me` or `it`: the function has an instance.
		internal Token? functionToken; // None for a step of an `init` without a name.
		internal Token nameToken;
		internal Module? module;
		internal TypeDefine? type; // None for a function of a module.
		internal Parser parser; // At the `{` of the body.
		internal bool isUsed;

		// The step as it is written: `me.setup`, `me.update.before`, `thing.done`.
		internal string path()
		{
			var text = "";
			if (this.meToken != null) text += this.meToken.Value.toText() + ".";
			if (this.functionToken != null) text += this.functionToken.Value.toText() + ".";
			return text + this.nameToken.toText();
		}

		internal bool isSame(Body other)
		{
			if (this.type != other.type || this.type == null && this.module != other.module) return false;
			if ((this.meToken == null) != (other.meToken == null)) return false;
			if ((this.functionToken == null) != (other.functionToken == null)) return false;
			if (this.functionToken != null && !this.functionToken.Value.isText(other.functionToken!.Value)) return false;
			return this.nameToken.isText(other.nameToken);
		}

		// True when the body names `function`: every overload of a name is named by it.
		internal bool names(FuncDefine function)
		{
			if (this.type != null) { if (function.ownDefine != this.type) return false; }
			else if (function.ownDefine is TypeDefine || function.ownModule != this.module) return false;

			if (isInit(function))
			{
				if (this.meToken == null) return false;
				if (this.functionToken == null) return function.nameToken.kind != Token.Kind.LowerCaseWord;
				return function.nameToken.kind == Token.Kind.LowerCaseWord && function.nameToken.isText(this.functionToken.Value);
			}
			if (this.functionToken == null) return false;
			if ((function.meToken != null) != (this.meToken != null)) return false;
			return function.nameToken.kind == Token.Kind.LowerCaseWord && function.nameToken.isText(this.functionToken.Value);
		}
	}

	internal static readonly System.Collections.Generic.List<StepPoint> points = new();
	internal static readonly System.Collections.Generic.List<Body> bodies = new();

	// The steps `fillAll` has filled, kept for the records of the steps (`NameIndex`).
	internal static readonly System.Collections.Generic.List<StepPoint> filledPoints = new();
	internal static readonly System.Collections.Generic.List<Body> filledBodies = new();

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		throw new Compiler.Error($"A `step` is written in the body of a function: {this.keyToken.toError()}" + Compiler.guide("step"));
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		throw new Compiler.Error($"A `step` is written in the body of a function: {this.keyToken.toError()}" + Compiler.guide("step"));
	}

	private static bool isInit(FuncDefine function)
	{
		return function.keyToken.kind == Token.Kind.InitKeyword;
	}

	// How the body of this step is written.
	private string bodyPath()
	{
		var me = this.function.ownDefine is TypeDefine { nodeHost: not null } ? "it" : "me";
		if (isInit(this.function))
		{
			if (this.function.ownDefine is not TypeDefine) return this.nameToken.toText();
			if (this.function.nameToken.kind != Token.Kind.LowerCaseWord) return $"{me}.{this.nameToken.toText()}";
			return $"{me}.{this.function.nameToken.toText()}.{this.nameToken.toText()}";
		}
		if (this.function.meToken != null) return $"{me}.{this.function.nameToken.toText()}.{this.nameToken.toText()}";
		return $"{this.function.nameToken.toText()}.{this.nameToken.toText()}";
	}

	private bool isIn(FuncDefine function, Token name)
	{
		return this.function == function && this.nameToken.isText(name);
	}

	// Puts each body in the place of its `step`. Called once every `impl` block is attached.
	internal static void fillAll()
	{
		for (int i = 0; i < bodies.Count; ++i)
		{
			for (int j = 0; j < i; ++j)
			{
				if (bodies[j].isSame(bodies[i]))
					throw new Compiler.Error($"The step `{bodies[i].path()}` is written twice ({bodies[j].nameToken.toError()}): {bodies[i].nameToken.toError()}" + Compiler.guide("step"));
			}
		}

		foreach (var point in points)
		{
			if (isInit(point.function) && point.function.ownDefine is not TypeDefine)
				throw new Compiler.Error($"The `init` of a program or module has no steps: {point.keyToken.toError()}" + Compiler.guide("step"));
			if (point.function.nameToken.kind != Token.Kind.LowerCaseWord && !isInit(point.function))
				throw new Compiler.Error($"A `step` is written in an `init` or in a function with a name: {point.keyToken.toError()}" + Compiler.guide("step"));
			if (point.scope != point.function.definition)
				throw new Compiler.Error($"A `step` is written at the top of the function's body, not inside a branch or a loop: {point.keyToken.toError()}" + Compiler.guide("step"));

			foreach (var other in points)
			{
				if (other == point) break;
				if (other.isIn(point.function, point.nameToken))
					throw new Compiler.Error($"The step `{point.nameToken.toText()}` is named twice in this function ({other.nameToken.toError()}): {point.nameToken.toError()}" + Compiler.guide("step"));
			}

			// Every function of the same name has the step, so a call runs it whichever one is chosen.
			var functions = (point.function.ownScope as CodeScope)?.funcDefines;
			if (functions == null) functions = [];
			foreach (var other in functions)
			{
				if (other == point.function || other.ownDefine != point.function.ownDefine || other.ownModule != point.function.ownModule) continue;
				if (isInit(other) != isInit(point.function) || (other.meToken != null) != (point.function.meToken != null)) continue;
				var isNamed = other.nameToken.kind == Token.Kind.LowerCaseWord;
				if (isNamed != (point.function.nameToken.kind == Token.Kind.LowerCaseWord)) continue;
				if (isNamed && !other.nameToken.isText(point.function.nameToken)) continue;

				var isThere = false;
				foreach (var otherPoint in points)
				{
					if (otherPoint.isIn(other, point.nameToken)) isThere = true;
				}
				if (!isThere)
					throw new Compiler.Error($"Every function of one name has the same steps. The step `{point.nameToken.toText()}` ({point.nameToken.toError()}) is missing in: {other.nameToken.toError()}" + Compiler.guide("step"));
			}

			Body? found = null;
			foreach (var body in bodies)
			{
				if (body.nameToken.isText(point.nameToken) && body.names(point.function)) found = body;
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
						if (!local.nameToken.isText("me") && !local.nameToken.isText("it")) locals.Add(local.nameToken.toText());
					}
				}
				var scan = found.parser;
				scan.checkStepBody(locals, found.nameToken);

				var parser = found.parser;
				statements = parser.parseStepStatements(point.function.ownModule ?? found.module, point.function, point.scope);
			}
			else if (point.isRequired)
			{
				throw new Compiler.Error($"The step `{point.nameToken.toText()}` is `@required` and is not written. Write `step {point.bodyPath()} {{ ... }}`: {point.nameToken.toError()}" + Compiler.guide("step"));
			}
			point.scope.replaceNode(point, statements);
		}

		foreach (var body in bodies)
		{
			if (!body.isUsed)
				throw new Compiler.Error($"No function has the step `{body.path()}`: {body.nameToken.toError()}" + Compiler.guide("step"));
		}

		filledPoints.AddRange(points);
		filledBodies.AddRange(bodies);
		points.Clear();
		bodies.Clear();
	}
}
