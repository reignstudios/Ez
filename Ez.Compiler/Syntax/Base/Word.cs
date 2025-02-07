using System;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public struct Word
	{
		//public Hash hash { get; private set; }
		public string text { get; private set; }
		public Token token { get; private set; }

		public Word(string text)
		{
			this.text = text;
			this.token = new Token();
		}

		public Word(string text, Token token)
		{
			//this.hash = module.text.hash(token.slice.a, token.slice.b);
			this.text = text;
			this.token = token;
		}

		public override string ToString()
		{
			return text;
		}
	}

	public struct WordPath
	{
		public List<Word> words;

		public WordPath(string text)
		{
			this.words = new List<Word> { new Word(text) };
		}

		public WordPath(in string code, List<Token> tokens)
		{
			this.words = new List<Word>(tokens.Count);
			for (int i = 0; i < tokens.Count; ++i)
			{
				var wordToken = tokens[i];
				var wordText = code.Substring(wordToken.textStartIndex, wordToken.textStopIndex - wordToken.textStartIndex);
				this.words[i] = new Word(wordText, wordToken);
			}
		}

		public override string ToString()
		{
			string result = "";

			var lastIndex = this.words.Count - 1;
			for (int i = 0; i < this.words.Count; ++i)
			{
				result += this.words[i].text;
				if (i < lastIndex) result += '.';
			}

			return result;
		}

		public string asEzFilePath()
		{
			string result = "";

			var lastIndex = this.words.Count - 1;
			for (int i = 0; i < this.words.Count; ++i)
			{
				result += this.words[i].text;
				if (i < lastIndex) result += '/';
			}

			return result + ".ez";
		}

		public void print()
		{
			var lastIndex = this.words.Count - 1;
			for (int i = 0; i < this.words.Count; ++i)
			{
				Console.Write(this.words[i].text);
				if (i < lastIndex) Console.Write('.');
			}
		}
	}
}
