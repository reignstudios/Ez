#include <time.h>
#include <stdio.h>
#include <stdlib.h>
#include <stdbool.h>

//#define BUMP_SIMPLE
//#define BUMP_DYNAMIC

#if defined(BUMP_SIMPLE)
#include "BumpAlloc_Simple.h"
#elif defined(BUMP_DYNAMIC)
#include "BumpAlloc_Dynamic.h"
#endif

/* --- */

struct Node
{
	#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
	struct Node* _next;
	#endif
	
	int x;
	int y;
	struct Node* left;
	struct Node* right;
};

#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
struct BumpAlloc bump_alloc;
struct Node* Node_root = NULL;
#endif

static struct Node* Node(int x)
{
	struct Node* me;
	#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
	if (!Node_root) {
		me = (struct Node*)BumpAlloc_alloc(&bump_alloc, sizeof(struct Node));
	}
	else {
		me = Node_root;
		Node_root = Node_root->_next;
	}
	#else
	me = (struct Node*)malloc(sizeof(struct Node));
	#endif
	
	me->x = x;
	me->y = rand();
	me->left = NULL;
	me->right = NULL;
	return me;
}

static void Node_free(struct Node* me)
{
	if (me->left) Node_free(me->left);
	if (me->right) Node_free(me->right);
	
	#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
	me->_next = Node_root;
	Node_root = me;
	#else
	free(me);
	//free_sized(me, sizeof(struct Node));
	#endif
}

/* --- */

struct Split2
{
	struct Node* left;
	struct Node* right;
};

struct Split3
{
	struct Node* left;
	struct Node* equal;
	struct Node* right;
};

static struct Split2 Split2(struct Node* left, struct Node* right)
{
	struct Split2 me;
	me.left = left;
	me.right = right;
	return me;
}

static struct Split3 Split3(struct Node* left, struct Node* equal, struct Node* right)
{
	struct Split3 me;
	me.left = left;
	me.equal = equal;
	me.right = right;
	return me;
}

/* --- */

static struct Node* merge2(struct Node* left, struct Node* right)
{
	if (!left) return right;
	if (!right) return left;

	if (left->y < right->y)
	{
		left->right = merge2(left->right, right);
		return left;
	}
	else
	{
		right->left = merge2(left, right->left);
		return right;
	}
}

static struct Node* merge3(struct Node* left, struct Node* equal, struct Node* right)
{
	return merge2(merge2(left, equal), right);
}

/* --- */

static struct Split2 Node_split2(struct Node* me, int value)
{
	if (!me) return Split2(NULL, NULL);

	if (me->x < value)
	{
		struct Split2 splitPair = Node_split2(me->right, value);
		me->right = splitPair.left;
		return Split2(me, splitPair.right);
	}
	else
	{
		struct Split2 splitPair = Node_split2(me->left, value);
		me->left = splitPair.right;
		return Split2(splitPair.left, me);
	}
}

static struct Split3 Node_split3(struct Node* me, int value)
{
	struct Split2 lowerOther = Node_split2(me, value);
	struct Split2 equalGreater = Node_split2(lowerOther.right, value + 1);
	return Split3(lowerOther.left, equalGreater.left, equalGreater.right);
}

/* --- */

struct Tree
{
	struct Node* root;
};

static struct Tree* Tree()
{
	struct Tree* me;
	#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
	me = (struct Tree*)BumpAlloc_alloc(&bump_alloc, sizeof(struct Tree));
	#else
	me = (struct Tree*)malloc(sizeof(struct Tree));
	#endif
	
	me->root = NULL;
	return me;
}

static bool Tree_hasValue(struct Tree* me, int x)
{
	struct Split3 split = Node_split3(me->root, x);
	bool res = (split.equal != NULL);
	me->root = merge3(split.left, split.equal, split.right);
	return res;
}

static void Tree_insert(struct Tree* me, int x)
{
	struct Split3 split = Node_split3(me->root, x);
	if (!split.equal) split.equal = Node(x);
	me->root = merge3(split.left, split.equal, split.right);
}

static void Tree_erase(struct Tree* me, int x)
{
	struct Split3 split = Node_split3(me->root, x);
	me->root = merge2(split.left, split.right);
	
	if (split.equal) Node_free(split.equal);
}

/* --- */

int main(void)
{
	srand(time(0));
	
	#if defined(BUMP_SIMPLE) || defined(BUMP_DYNAMIC)
	BumpAlloc_setup();
	bump_alloc = BumpAlloc(32); // NOTE: 32 pages is enough to run benchmark.
	#endif
	
	struct Tree* tree = Tree();
	int cur = 5;
	int res = 0;
	
	double start_time = clock();
	
	for (int i = 1; i < 1000000; i++)
	{
		int mode = i % 3;
		cur = (cur * 57 + 43) % 10007;
		
		if (mode == 0) Tree_insert(tree, cur);
		else if (mode == 1) Tree_erase(tree, cur);
		else if (mode == 2) res += Tree_hasValue(tree, cur);
	}
	
	double end_time = clock();
	double elapsed_time = (end_time - start_time) / (double)CLOCKS_PER_SEC;
	
	printf("Elapsed: %.4f\n", elapsed_time);
	printf("Result: %i\n", res);
	
	return 0;
}