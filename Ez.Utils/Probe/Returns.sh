#!/bin/sh
# Measures how the C compilers of this machine return a struct: in registers, or through a destination the caller
# passes ("memory"). The answer is what `Returns` in `[ABI]` of the target profile should agree with.
#   sh Returns.sh              tries `gcc` and `clang`
#   sh Returns.sh cc clang-19  tries the compilers named
#
# The answer is read from what the compiler writes, in two ways:
#   IR:   Clang marks a destination as `sret` in its IR. Works on every architecture.
#   asm:  a function without parameters that reads the register of the first argument was handed a destination.
#         Known for x86_64 with the System V convention (%rdi). Other architectures print `?`.
# A shape is a line `name|fields`. The `res_` shapes are a value with its status, as a function that can fail returns.
work=$(mktemp -d) || exit 1
trap 'rm -rf "$work"' EXIT
cd "$work" || exit 1

cat > shapes.txt <<'SHAPES'
b1|char a;
b2|char a; char b;
b3|char a[3];
i4|int a;
f4|float a;
b5|char a[5];
b7|char a[7];
l8|long long a;
d8|double a;
u8|union { long long a; double b; } u;
i4b1|int a; char b;
i12|int a; int b; int c;
f12|float a; float b; float c;
l8b1|long long a; char b;
l16|long long a; long long b;
d16|double a; double b;
l8d8|long long a; double b;
d8l8|double a; long long b;
f16|float a; float b; float c; float d;
p8i4|void *a; int b;
nest16|struct { int a; float b; } x; struct { double c; } y;
b16|char a[16];
ld|long double a;
b17|char a[17];
i20|int a[5];
l8l8b1|long long a; long long b; char c;
l24|long long a; long long b; long long c;
d24|double a; double b; double c;
d32|double a; double b; double c; double d;
weak|void *item; void *gen;
traitWeak|void *item; void *table; void *gen;
res_b1|char item; unsigned char status;
res_i4|int item; unsigned char status;
res_l8|long long item; unsigned char status;
res_d8|double item; unsigned char status;
res_p8|void *item; unsigned char status;
res_i12|struct { int a; int b; int c; } item; unsigned char status;
res_l16|struct { long long a; long long b; } item; unsigned char status;
SHAPES

{
	echo '#include <string.h>'
	echo '#include <stdio.h>'
	while IFS='|' read -r name fields; do
		echo "struct $name { $fields }; struct $name make_$name(void) { struct $name s; memset(&s, 1, sizeof s); return s; }"
	done < shapes.txt
	echo 'int main(void) {'
	while IFS='|' read -r name fields; do
		echo "	printf(\"$name %d\\n\", (int)sizeof(struct $name));"
	done < shapes.txt
	echo '	return 0; }'
} > shapes.c

compilers=${*:-gcc clang}
machine=$(uname -m)
echo "Machine: $(uname -s) $machine"

for cc in $compilers; do
	if ! command -v "$cc" > /dev/null 2>&1; then
		echo
		echo "$cc: not on this machine"
		continue
	fi
	if ! $cc -w -O2 shapes.c -o sizes.out 2> build.log || ! ./sizes.out > sizes.txt; then
		echo
		echo "$cc: the shapes do not compile"
		cat build.log
		continue
	fi
	$cc -w -O2 -S -fno-asynchronous-unwind-tables shapes.c -o shapes.s 2> /dev/null
	rm -f shapes.ll
	$cc -w -O2 -S -emit-llvm shapes.c -o shapes.ll 2> /dev/null
	# Only Clang writes IR; GCC takes the option for another one and writes assembly.
	if ! grep -q '^define' shapes.ll 2> /dev/null; then rm -f shapes.ll; fi

	echo
	echo "$cc: $($cc --version | head -1)"
	printf '  %-10s %5s  %-8s %-8s\n' shape bytes asm IR
	largest=0
	smallest=0
	while read -r name size; do
		asm='?'
		if [ "$machine" = x86_64 ] && [ "$(uname -s)" != Windows_NT ] && [ -f shapes.s ]; then
			# The lines of the function: from its label to its `.size`.
			if awk -v label="make_$name:" '$1 == label { on = 1; next } on && $1 == ".size" { on = 0 } on' shapes.s | grep -q '%[re]di'; then
				asm=memory
			else
				asm=regs
			fi
		fi
		ir='?'
		if [ -f shapes.ll ]; then
			if grep -E "^define.*@make_$name\(" shapes.ll | grep -q sret; then ir=memory; else ir=regs; fi
		fi
		printf '  %-10s %5s  %-8s %-8s\n' "$name" "$size" "$asm" "$ir"

		answer=$asm
		if [ "$answer" = '?' ]; then answer=$ir; fi
		if [ "$answer" = regs ] && [ "$size" -gt "$largest" ]; then largest=$size; fi
		if [ "$answer" = memory ] && { [ "$smallest" -eq 0 ] || [ "$size" -lt "$smallest" ]; }; then smallest=$size; fi
		if [ "$asm" != '?' ] && [ "$ir" != '?' ] && [ "$asm" != "$ir" ]; then echo "  ^ the two ways disagree"; fi
	done < sizes.txt
	echo "  Largest in registers: $largest bytes. Smallest through a destination: $smallest bytes."
done
