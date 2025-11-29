using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public abstract class Node : CanParse
	{
		public HasScope context { get; private set; }

		public Node(HasScope context)
		{
			this.context = context;
		}

		public abstract void parse(ref Parser parser);
		public abstract void print(int indentation);

		// NOTE: These execute in the order they are declare here.
		public virtual void resolveTypeDefinitions() { }
		public virtual void resolveFuncDefinitions() { }
		public virtual void resolveVarDefinitions() { }
		public virtual void resolveExpressions() { }

		public virtual TypeDefinition getTypeDefinition() => null;
	}
}
