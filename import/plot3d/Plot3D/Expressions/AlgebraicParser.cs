using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace Plot3D.Expressions
{
    /// <summary>
    /// Compiles a text expression in x and y, such as <c>sinc(sqrt(x^2 + y^2))</c>, into a
    /// <c>Func&lt;double, double, double&gt;</c>: tokenizer, shunting-yard to postfix, then an expression tree compiled
    /// to IL (interpreted where code generation is not available, e.g. WebAssembly).
    /// Operators + - * / % ^ (right associative) and unary minus; functions sin cos tan asin acos atan sinh cosh tanh
    /// sqrt abs exp ln log ceil floor sinc, and max min pow atan2 with two arguments; constants pi and e.
    /// </summary>
    public class AlgebraicParser
    {
        private enum TokenType
        {
            Number,
            Variable,
            Operator,
            Function,
            LeftParen,
            RightParen,
            Comma
        }

        private sealed class Token
        {
            public TokenType Type { get; }
            public string Value { get; }

            public Token(TokenType type, string value)
            {
                Type = type;
                Value = value;
            }
        }

        private sealed class OperatorInfo
        {
            public int Precedence { get; }
            public bool IsRightAssociative { get; }

            public OperatorInfo(int precedence, bool isRightAssociative)
            {
                Precedence = precedence;
                IsRightAssociative = isRightAssociative;
            }
        }

        private sealed class FunctionInfo
        {
            public MethodInfo Method { get; }
            public int ArgCount { get; }

            public FunctionInfo(MethodInfo method, int argCount)
            {
                Method = method;
                ArgCount = argCount;
            }
        }

        // Definição de precedência e associatividade dos operadores
        private static readonly Dictionary<string, OperatorInfo> Operators = new Dictionary<string, OperatorInfo>
        {
            { "+",  new OperatorInfo(2, false) },
            { "-",  new OperatorInfo(2, false) },
            { "*",  new OperatorInfo(3, false) },
            { "/",  new OperatorInfo(3, false) },
            { "%",  new OperatorInfo(3, false) },
            { "^",  new OperatorInfo(4, true) },
            { "u-", new OperatorInfo(5, true) } // Menos unário (ex: -x ou -sin(y))
        };

        // Mapeamento de funções matemáticas (Math e funções customizadas como Sinc)
        private static readonly Dictionary<string, FunctionInfo> Functions = new Dictionary<string, FunctionInfo>(StringComparer.OrdinalIgnoreCase)
        {
            { "sin",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Sin), new[] { typeof(double) }), 1) },
            { "cos",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Cos), new[] { typeof(double) }), 1) },
            { "tan",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Tan), new[] { typeof(double) }), 1) },
            { "asin",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Asin), new[] { typeof(double) }), 1) },
            { "acos",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Acos), new[] { typeof(double) }), 1) },
            { "atan",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Atan), new[] { typeof(double) }), 1) },
            { "sinh",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Sinh), new[] { typeof(double) }), 1) },
            { "cosh",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Cosh), new[] { typeof(double) }), 1) },
            { "tanh",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Tanh), new[] { typeof(double) }), 1) },
            { "sqrt",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Sqrt), new[] { typeof(double) }), 1) },
            { "abs",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(double) }), 1) },
            { "exp",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Exp), new[] { typeof(double) }), 1) },
            { "ln",    new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Log), new[] { typeof(double) }), 1) },
            { "log",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Log10), new[] { typeof(double) }), 1) },
            { "ceil",  new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Ceiling), new[] { typeof(double) }), 1) },
            { "floor", new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Floor), new[] { typeof(double) }), 1) },
            { "sinc",  new FunctionInfo(typeof(AlgebraicParser).GetMethod(nameof(Sinc), BindingFlags.Public | BindingFlags.Static), 1) },
            { "max",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Max), new[] { typeof(double), typeof(double) }), 2) },
            { "min",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Min), new[] { typeof(double), typeof(double) }), 2) },
            { "pow",   new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Pow), new[] { typeof(double), typeof(double) }), 2) },
            { "atan2", new FunctionInfo(typeof(Math).GetMethod(nameof(Math.Atan2), new[] { typeof(double), typeof(double) }), 2) }
        };

        // Constantes matemáticas suportadas
        private static readonly Dictionary<string, double> Constants = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "pi", Math.PI },
            { "e", Math.E }
        };

        /// <summary>
        /// Função sinc não-normalizada: sin(x) / x para x != 0, e 1.0 para x == 0.
        /// </summary>
        public static double Sinc(double x)
        {
            if (Math.Abs(x) < 1e-8)
            {
                // Expansão de Taylor de 2ª ordem evita divisão por zero e perda de precisão próximo a 0
                return 1.0 - (x * x) / 6.0;
            }
            return Math.Sin(x) / x;
        }

        /// <summary>
        /// Compila uma expressão matemática em texto para um delegado Func&lt;double, double, double&gt; f(x, y).
        /// </summary>
        public static Func<double, double, double> Compile(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("A expressão não pode ser vazia.");

            List<Token> tokens = Tokenize(expression);
            Queue<Token> rpn = ConvertToRpn(tokens);
            return BuildCompiledDelegate(rpn);
        }

        // 1. Análise Léxica (Tokenizer)
        private static List<Token> Tokenize(string input)
        {
            var tokens = new List<Token>();
            int i = 0;

            while (i < input.Length)
            {
                char c = input[i];

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                // Números (inteiros ou decimais com ponto, incluindo notação científica ex: 1e-5)
                if (char.IsDigit(c) || c == '.')
                {
                    int start = i;
                    while (i < input.Length && (char.IsDigit(input[i]) || input[i] == '.'))
                    {
                        i++;
                    }

                    // Suporte opcional a expoente numérico (ex: 1.5e-3 ou 2E+4)
                    if (i < input.Length && (input[i] == 'e' || input[i] == 'E'))
                    {
                        int expPos = i;
                        i++;
                        if (i < input.Length && (input[i] == '+' || input[i] == '-'))
                        {
                            i++;
                        }
                        if (i < input.Length && char.IsDigit(input[i]))
                        {
                            while (i < input.Length && char.IsDigit(input[i]))
                            {
                                i++;
                            }
                        }
                        else
                        {
                            i = expPos; // Não era expoente numérico, recua
                        }
                    }

                    string numStr = input.Substring(start, i - start);
                    double parsed;
                    if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                        throw new FormatException("Número inválido: '" + numStr + "'");

                    tokens.Add(new Token(TokenType.Number, numStr));
                    continue;
                }

                // Identificadores: Variáveis (x, y), Constantes (pi, e) ou Funções (sin, sinc, etc.)
                if (char.IsLetter(c))
                {
                    int start = i;
                    while (i < input.Length && char.IsLetterOrDigit(input[i]))
                    {
                        i++;
                    }

                    string name = input.Substring(start, i - start).ToLowerInvariant();
                    double constVal;

                    if (name == "x" || name == "y")
                    {
                        tokens.Add(new Token(TokenType.Variable, name));
                    }
                    else if (Constants.TryGetValue(name, out constVal))
                    {
                        tokens.Add(new Token(TokenType.Number, constVal.ToString("R", CultureInfo.InvariantCulture)));
                    }
                    else if (Functions.ContainsKey(name))
                    {
                        tokens.Add(new Token(TokenType.Function, name));
                    }
                    else
                    {
                        throw new ArgumentException("Identificador ou função desconhecida: '" + name + "'");
                    }
                    continue;
                }

                // Parênteses e Vírgula
                if (c == '(')
                {
                    tokens.Add(new Token(TokenType.LeftParen, "("));
                    i++;
                    continue;
                }
                if (c == ')')
                {
                    tokens.Add(new Token(TokenType.RightParen, ")"));
                    i++;
                    continue;
                }
                if (c == ',')
                {
                    tokens.Add(new Token(TokenType.Comma, ","));
                    i++;
                    continue;
                }

                // Operadores
                string op = c.ToString();
                if (Operators.ContainsKey(op))
                {
                    bool isUnaryContext = false;
                    if (tokens.Count == 0)
                    {
                        isUnaryContext = true;
                    }
                    else
                    {
                        TokenType prevType = tokens[tokens.Count - 1].Type;
                        isUnaryContext = prevType == TokenType.LeftParen ||
                                         prevType == TokenType.Comma ||
                                         prevType == TokenType.Operator;
                    }

                    if (isUnaryContext && op == "-")
                    {
                        tokens.Add(new Token(TokenType.Operator, "u-"));
                    }
                    else if (isUnaryContext && op == "+")
                    {
                        // Ignora '+' unário (ex: +x)
                    }
                    else
                    {
                        tokens.Add(new Token(TokenType.Operator, op));
                    }
                    i++;
                    continue;
                }

                throw new FormatException("Caractere inesperado na expressão: '" + c + "'");
            }

            return tokens;
        }

        // 2. Algoritmo Shunting Yard (Infixa -> Pós-fixa / RPN)
        private static Queue<Token> ConvertToRpn(List<Token> tokens)
        {
            var output = new Queue<Token>();
            var stack = new Stack<Token>();

            foreach (Token token in tokens)
            {
                switch (token.Type)
                {
                    case TokenType.Number:
                    case TokenType.Variable:
                        output.Enqueue(token);
                        break;

                    case TokenType.Function:
                        stack.Push(token);
                        break;

                    case TokenType.Comma:
                        while (stack.Count > 0 && stack.Peek().Type != TokenType.LeftParen)
                        {
                            output.Enqueue(stack.Pop());
                        }
                        if (stack.Count == 0)
                            throw new FormatException("Vírgula mal posicionada ou parênteses desbalanceados.");
                        break;

                    case TokenType.Operator:
                        OperatorInfo o1 = Operators[token.Value];
                        while (stack.Count > 0 && stack.Peek().Type == TokenType.Operator)
                        {
                            OperatorInfo o2 = Operators[stack.Peek().Value];
                            if ((!o1.IsRightAssociative && o1.Precedence <= o2.Precedence) ||
                                (o1.IsRightAssociative && o1.Precedence < o2.Precedence))
                            {
                                output.Enqueue(stack.Pop());
                            }
                            else
                            {
                                break;
                            }
                        }
                        stack.Push(token);
                        break;

                    case TokenType.LeftParen:
                        stack.Push(token);
                        break;

                    case TokenType.RightParen:
                        while (stack.Count > 0 && stack.Peek().Type != TokenType.LeftParen)
                        {
                            output.Enqueue(stack.Pop());
                        }
                        if (stack.Count == 0)
                            throw new FormatException("Parênteses desbalanceados: ')' sem '(' correspondente.");

                        stack.Pop(); // Remove o '('

                        if (stack.Count > 0 && stack.Peek().Type == TokenType.Function)
                        {
                            output.Enqueue(stack.Pop());
                        }
                        break;
                }
            }

            while (stack.Count > 0)
            {
                Token top = stack.Pop();
                if (top.Type == TokenType.LeftParen || top.Type == TokenType.RightParen)
                    throw new FormatException("Parênteses desbalanceados na expressão.");

                output.Enqueue(top);
            }

            return output;
        }

        // 3. Compilação da RPN via Expression Trees para código nativo IL
        private static Func<double, double, double> BuildCompiledDelegate(Queue<Token> rpn)
        {
            ParameterExpression paramX = Expression.Parameter(typeof(double), "x");
            ParameterExpression paramY = Expression.Parameter(typeof(double), "y");
            var stack = new Stack<Expression>();

            MethodInfo powMethod = typeof(Math).GetMethod(nameof(Math.Pow), new[] { typeof(double), typeof(double) });

            while (rpn.Count > 0)
            {
                Token token = rpn.Dequeue();

                switch (token.Type)
                {
                    case TokenType.Number:
                        double val = double.Parse(token.Value, CultureInfo.InvariantCulture);
                        stack.Push(Expression.Constant(val, typeof(double)));
                        break;

                    case TokenType.Variable:
                        stack.Push(token.Value == "x" ? paramX : paramY);
                        break;

                    case TokenType.Operator:
                        if (token.Value == "u-")
                        {
                            if (stack.Count < 1)
                                throw new FormatException("Operando ausente para negação unária.");
                            stack.Push(Expression.Negate(stack.Pop()));
                        }
                        else
                        {
                            if (stack.Count < 2)
                                throw new FormatException("Operandos insuficientes para '" + token.Value + "'.");

                            Expression right = stack.Pop();
                            Expression left = stack.Pop();
                            Expression opExpr;

                            switch (token.Value)
                            {
                                case "+": opExpr = Expression.Add(left, right); break;
                                case "-": opExpr = Expression.Subtract(left, right); break;
                                case "*": opExpr = Expression.Multiply(left, right); break;
                                case "/": opExpr = Expression.Divide(left, right); break;
                                case "%": opExpr = Expression.Modulo(left, right); break;
                                case "^": opExpr = Expression.Call(powMethod, left, right); break;
                                default:
                                    throw new InvalidOperationException("Operador não suportado: " + token.Value);
                            }

                            stack.Push(opExpr);
                        }
                        break;

                    case TokenType.Function:
                        FunctionInfo funcInfo = Functions[token.Value];
                        if (stack.Count < funcInfo.ArgCount)
                            throw new FormatException("Argumentos insuficientes para a função '" + token.Value + "'.");

                        var args = new Expression[funcInfo.ArgCount];
                        for (int i = funcInfo.ArgCount - 1; i >= 0; i--)
                        {
                            args[i] = stack.Pop();
                        }
                        stack.Push(Expression.Call(funcInfo.Method, args));
                        break;
                }
            }

            if (stack.Count != 1)
                throw new FormatException("Expressão malformada: sobraram valores na pilha de avaliação.");

            Expression<Func<double, double, double>> lambda =
                Expression.Lambda<Func<double, double, double>>(stack.Pop(), paramX, paramY);

            return lambda.Compile();
        }
    }
}
