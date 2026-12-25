namespace Ez;

// The entity that owns the current row of an `all` loop, as a binding of a trait: `all owner Entity, life Life`.
// The instance comes from the entity type's own array, and the table from the row, where it was set once per type.
internal sealed class AllOwner : Node
{
	internal Node owners; // The row's pointer to the entity type's array of instances.
	internal Node table; // The row's table of the trait for that entity type.
	internal Node index;
	internal TypeName trait;
	internal Node? offset; // For `up parent Jointed`: where the node is inside the instance. Its table is nil where no node above implements the trait.

	internal AllOwner(Node owners, Node table, Node index, TypeName trait)
	{
		this.owners = owners;
		this.table = table;
		this.index = index;
		this.trait = trait;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.owners.resolveStructure(ownModule, ownScope, null);
		this.table.resolveStructure(ownModule, ownScope, null);
		this.index.resolveStructure(ownModule, ownScope, null);
		this.offset?.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.owners.resolveStatements(ownModule, ownScope, null, caller);
		this.table.resolveStatements(ownModule, ownScope, null, caller);
		this.index.resolveStatements(ownModule, ownScope, null, caller);
		this.offset?.resolveStatements(ownModule, ownScope, null, caller);
	}

	public override TypeName? getTypeName() { return this.trait; }
	public override TypeDefine? getTypeDefine() { return this.trait.getTypeDefine(); }
}

// In the setup of a loop's table: one row learns where its entity type keeps its instances, and the table
// with which that type implements the trait of the loop's owner.
internal sealed class AllOwnerSetup : Node
{
	internal Node owners; // The row's field for the array.
	internal Node table; // The row's field for the table.
	internal Node entities; // The entity type's array of instances.
	internal TypeDefine entity;
	internal TypeDefine trait;

	// For `up parent Jointed`: the type of the node above whose table the row gets (nil when there is none),
	// the fields from the instance to that node, and the row's field for where the node is.
	internal TypeDefine? implementer;
	internal VarDefine[]? path;
	internal Node? offset;

	internal AllOwnerSetup(Node owners, Node table, Node entities, TypeDefine entity, TypeDefine trait)
	{
		this.owners = owners;
		this.table = table;
		this.entities = entities;
		this.entity = entity;
		this.trait = trait;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.owners.resolveStructure(ownModule, ownScope, null);
		this.table.resolveStructure(ownModule, ownScope, null);
		this.entities.resolveStructure(ownModule, ownScope, null);
		this.offset?.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.owners.resolveStatements(ownModule, ownScope, null, caller);
		this.table.resolveStatements(ownModule, ownScope, null, caller);
		this.entities.resolveStatements(ownModule, ownScope, null, caller);
		this.offset?.resolveStatements(ownModule, ownScope, null, caller);
	}
}

// The end of one pass through the body of an `all` loop.
// - The body may have freed entities: the count the loop runs to shrinks with the live count. It never grows,
//   so an entity created during the loop is not visited by it.
// - The body may have freed the entity the loop binds, and removal puts the last row in its place: the index
//   stays where it is while the slot holds another instance than the one the pass began with.
// - The body may have created an entity the loop may visit, which can move the arrays: they are read again.
internal sealed class AllAdvance : Node
{
	internal AllAction all;
	internal Node index;
	internal Node count;
	internal Node live; // The live count of the row's entity type.
	internal Node? bound; // The entity the pass began with, when the loop binds one.
	internal Node? slot; // The entity in the slot now.
	internal Node[] storage; // Pairs: an array the loop reads, and where the row keeps its address.

	internal AllAdvance(AllAction all, Node index, Node count, Node live, Node? bound, Node? slot, Node[] storage)
	{
		this.all = all;
		this.index = index;
		this.count = count;
		this.live = live;
		this.bound = bound;
		this.slot = slot;
		this.storage = storage;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.index.resolveStructure(ownModule, ownScope, null);
		this.count.resolveStructure(ownModule, ownScope, null);
		this.live.resolveStructure(ownModule, ownScope, null);
		this.bound?.resolveStructure(ownModule, ownScope, null);
		this.slot?.resolveStructure(ownModule, ownScope, null);
		foreach (var node in this.storage) node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.index.resolveStatements(ownModule, ownScope, null, caller);
		this.count.resolveStatements(ownModule, ownScope, null, caller);
		this.live.resolveStatements(ownModule, ownScope, null, caller);
		this.bound?.resolveStatements(ownModule, ownScope, null, caller);
		this.slot?.resolveStatements(ownModule, ownScope, null, caller);
		foreach (var node in this.storage) node.resolveStatements(ownModule, ownScope, null, caller);
	}
}
