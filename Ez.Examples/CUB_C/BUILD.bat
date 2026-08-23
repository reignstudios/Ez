echo Building...

:: gcc -O3 -flto -ffast-math CUB1.c -s -o bin/CUB1
:: gcc -O3 -flto -ffast-math CUB2.c -s -o bin/CUB2

:: g++ -O3 -flto -ffast-math CUB2.cc -s -o bin/CUB2_Cpp

gcc -O3 -flto -ffast-math CUB1_Bump.c -s -o bin/CUB1_Malloc
gcc -O3 -flto -ffast-math -DBUMP_SIMPLE CUB1_Bump.c -s -o bin/CUB1_BumpSimple
gcc -O3 -flto -ffast-math -DBUMP_DYNAMIC CUB1_Bump.c -s -o bin/CUB1_BumpDynamic

gcc -O3 -flto -ffast-math CUB2_Bump.c -s -o bin/CUB2_Malloc
gcc -O3 -flto -ffast-math -DBUMP_SIMPLE CUB2_Bump.c -s -o bin/CUB2_BumpSimple
gcc -O3 -flto -ffast-math -DBUMP_DYNAMIC CUB2_Bump.c -s -o bin/CUB2_BumpDynamic