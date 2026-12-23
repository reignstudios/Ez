#include <iostream>
#include <memory>

// ---

struct Node
{
	int x;
	int y;
	Node* left;
	Node* right;
	
	Node(int x)
	{
		this->x = x;
		this->y = rand();
		this->left = nullptr;
		this->right = nullptr;
	}
	
	~Node()
	{
		delete left;
		delete right;
	}
};

// ---

static Node* merge2(Node* lower, Node* greater)
{
    if (!lower) return greater;
    if (!greater) return lower;

    if (lower->y < greater->y)
	{
        lower->right = merge2(lower->right, greater);
        return lower;
    }
    else
	{
        greater->left = merge2(lower, greater->left);
        return greater;
    }
}

static Node* merge3(Node* lower, Node* equal, Node* greater)
{
    return merge2(merge2(lower, equal), greater);
}

// ---

static void split2(Node* orig, Node*& lower, Node*& greaterOrEqual, int val)
{
    if (!orig)
	{
        lower = greaterOrEqual = nullptr;
        return;
    }

    if (orig->x < val)
	{
        lower = orig;
        split2(lower->right, lower->right, greaterOrEqual, val);
    }
    else
	{
        greaterOrEqual = orig;
        split2(greaterOrEqual->left, lower, greaterOrEqual->left, val);
    }
}

static void split3(Node* orig, Node*& lower, Node*& equal, Node*& greater, int val)
{
    Node* equalOrGreater;
    split2(orig, lower, equalOrGreater, val);
    split2(equalOrGreater, equal, greater, val + 1);
}

// ---

struct Tree
{
    Node* root;
	
    Tree() { this->root = nullptr; }
    ~Tree() { delete this->root; }

    bool hasValue(int x);
    void insert(int x);
    void erase(int x);
};

bool Tree::hasValue(int x)
{
    Node* lower;
	Node* equal;
	Node* greater;
    split3(this->root, lower, equal, greater, x);
	
    bool res = (equal != nullptr);
    this->root = merge3(lower, equal, greater);
	return res;
}

void Tree::insert(int x)
{
    Node* lower;
	Node* equal;
	Node* greater;
    split3(this->root, lower, equal, greater, x);
    if (!equal) equal = new Node(x);

    this->root = merge3(lower, equal, greater);
}

void Tree::erase(int x)
{
    Node* lower;
	Node* equal;
	Node* greater;
    split3(this->root, lower, equal, greater, x);
    this->root = merge2(lower, greater);
	
    delete equal;
}

// ---

int main(void)
{
    srand(time(0));

    auto tree = Tree();
    int cur = 5;
    int res = 0;
	
	double start_time = clock();
	
    for(int i = 1; i < 1000000; i++)
	{
        int mode = i % 3;
        cur = (cur * 57 + 43) % 10007;
		
        if (mode == 0) tree.insert(cur);
        else if (mode == 1) tree.erase(cur);
        else if(mode == 2) res += tree.hasValue(cur);
    }
	
	double end_time = clock();
    double elapsed_time = (end_time - start_time) / (double)CLOCKS_PER_SEC;
    
	std::cout << "Elapsed: " << elapsed_time << std::endl;
    std::cout << "Result: " << res << std::endl;
	
    return 0;
}