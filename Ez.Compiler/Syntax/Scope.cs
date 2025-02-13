namespace Ez;

//using System.Linq;
//using System.Collections.Generic;

// ---

//public abstract class Scope : Node, HasModules
//{
//	public List<Node>? nodes { get; private set; }
//	public List<Module>? modules { get; private set; } // !
//	public List<TypeDefine>? typeDefines { get; private set; } // !
//	public List<FuncDefine>? funcDefines { get; private set; } // !
//	public List<VarDefine>? varDefines { get; private set; } // !

//	public Scope() : base()
//	{
//	}

//	public void add(Node node)
//	{
//		this.addNode(node);

//		if (node is Module module) { this.addModule(module); }
//		else if (node is TypeDefine typeDef) { this.addTypeDef(typeDef); }
//		else if (node is FuncDefine funcDef) { this.addFuncDef(funcDef); }
//		else if (node is VarDefine varDef) { this.addVarDef(varDef); }
//	}

//	private void addNode(Node node)
//	{
//		if (this.nodes == null) this.nodes = new List<Node>();

//		//node.index = this.nodes.Count;
//		//node.scope = this;

//		this.nodes.Add(node);
//	}

//	private void addModule(Module module)
//	{
//		if (this.modules == null) this.modules = new List<Module>();
//		this.modules.Add(module);
//	}

//	private void addTypeDef(TypeDefine typeDef)
//	{
//		if (this.typeDefines == null) this.typeDefines = new List<TypeDefine>();
//		this.typeDefines.Add(typeDef);
//	}

//	private void addFuncDef(FuncDefine funcDef)
//	{
//		if (this.funcDefines == null) this.funcDefines = new List<FuncDefine>();
//		this.funcDefines.Add(funcDef);
//	}

//	private void addVarDef(VarDefine varDef)
//	{
//		if (this.varDefines == null) this.varDefines = new List<VarDefine>();
//		this.varDefines.Add(varDef);
//	}

//	// ---

//	//public Module? resolveModule(Token nameToken)
//	//{
//	//	var module = this.modules?.FirstOrDefault(m => m.nameToken.isToken(nameToken));
//	//	if (module != null) { return module; }
//	//	else { return this.scope?.resolveModule(nameToken); }
//	//}

//	//public TypeDefine? resolveTypeDefine(Token nameToken)
//	//{
//	//	var typeDef = this.typeDefines?.FirstOrDefault(t => t.nameToken.isToken(nameToken));
//	//	if (typeDef != null) { return typeDef; }
//	//	else { return this.scope?.resolveTypeDefine(nameToken); }
//	//}

//	//public FuncDefine? resolveFuncDefine(Token nameToken)
//	//{
//	//	var funcDef = this.funcDefines?.FirstOrDefault(f => f.nameToken.isToken(nameToken));
//	//	if (funcDef != null) { return funcDef; }
//	//	else { return this.scope?.resolveFuncDefine(nameToken); }
//	//}

//	//public VarDefine? resolveVarDefine(Token nameToken)
//	//{
//	//	var varDef = this.varDefines?.FirstOrDefault(v => v.nameToken.isToken(nameToken));
//	//	if (varDef != null) { return varDef; }
//	//	else { return this.scope?.resolveVarDefine(nameToken); }
//	//}
//}

//// ---

//public abstract class SourceScope : Scope
//{
//	public List<SourceFile> sources { get; private set; }

//	public SourceScope() : base()
//	{
//		this.sources = new List<SourceFile>();
//	}

//	public void addSource(SourceFile source)
//	{
//		this.sources.Add(source);
//	}
//}
