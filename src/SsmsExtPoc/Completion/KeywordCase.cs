using System;
using System.Collections.Generic;

namespace SsmsExtPoc.Completion
{
    /// <summary>打完保留字（或後面接「(」的內建函數）時轉成大寫。</summary>
    internal static class KeywordCase
    {
        /// <summary>T-SQL 保留字（當欄位名稱必須加方括號）。</summary>
        public static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ADD", "ALL", "ALTER", "AND", "ANY", "AS", "ASC", "AUTHORIZATION", "BACKUP", "BEGIN", "BETWEEN", "BREAK", "BROWSE",
            "BULK", "BY", "CASCADE", "CASE", "CHECK", "CHECKPOINT", "CLOSE", "CLUSTERED", "COALESCE", "COLLATE", "COLUMN",
            "COMMIT", "COMPUTE", "CONSTRAINT", "CONTAINS", "CONTAINSTABLE", "CONTINUE", "CONVERT", "CREATE", "CROSS", "CURRENT",
            "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP", "CURRENT_USER", "CURSOR", "DATABASE", "DBCC", "DEALLOCATE",
            "DECLARE", "DEFAULT", "DELETE", "DENY", "DESC", "DISK", "DISTINCT", "DISTRIBUTED", "DOUBLE", "DROP", "DUMP", "ELSE",
            "END", "ERRLVL", "ESCAPE", "EXCEPT", "EXEC", "EXECUTE", "EXISTS", "EXIT", "EXTERNAL", "FETCH", "FILE", "FILLFACTOR",
            "FOR", "FOREIGN", "FREETEXT", "FREETEXTTABLE", "FROM", "FULL", "FUNCTION", "GOTO", "GRANT", "GROUP", "HAVING",
            "HOLDLOCK", "IDENTITY", "IDENTITY_INSERT", "IDENTITYCOL", "IF", "IN", "INDEX", "INNER", "INSERT", "INTERSECT", "INTO",
            "IS", "JOIN", "KEY", "KILL", "LEFT", "LIKE", "LINENO", "LOAD", "MERGE", "NATIONAL", "NOCHECK", "NONCLUSTERED", "NOT",
            "NULL", "NULLIF", "OF", "OFF", "OFFSETS", "ON", "OPEN", "OPENDATASOURCE", "OPENQUERY", "OPENROWSET", "OPENXML",
            "OPTION", "OR", "ORDER", "OUTER", "OVER", "PERCENT", "PIVOT", "PLAN", "PRECISION", "PRIMARY", "PRINT", "PROC",
            "PROCEDURE", "PUBLIC", "RAISERROR", "READ", "READTEXT", "RECONFIGURE", "REFERENCES", "REPLICATION", "RESTORE",
            "RESTRICT", "RETURN", "REVERT", "REVOKE", "RIGHT", "ROLLBACK", "ROWCOUNT", "ROWGUIDCOL", "RULE", "SAVE", "SCHEMA",
            "SECURITYAUDIT", "SELECT", "SEMANTICKEYPHRASETABLE", "SEMANTICSIMILARITYDETAILSTABLE", "SEMANTICSIMILARITYTABLE",
            "SESSION_USER", "SET", "SETUSER", "SHUTDOWN", "SOME", "STATISTICS", "SYSTEM_USER", "TABLE", "TABLESAMPLE",
            "TEXTSIZE", "THEN", "TO", "TOP", "TRAN", "TRANSACTION", "TRIGGER", "TRUNCATE", "TRY_CONVERT", "TSEQUAL", "UNION",
            "UNIQUE", "UNPIVOT", "UPDATE", "UPDATETEXT", "USE", "USER", "VALUES", "VARYING", "VIEW", "WAITFOR", "WHEN", "WHERE",
            "WHILE", "WITH", "WITHIN", "WRITETEXT",
        };

        private static readonly HashSet<string> Functions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ABS", "ACOS", "APP_NAME", "ASCII", "ASIN", "ATAN", "ATN2", "AVG", "CAST", "CEILING", "CHAR", "CHARINDEX", "CHECKSUM",
            "CHOOSE", "CONCAT", "CONCAT_WS", "COS", "COT", "COUNT", "COUNT_BIG", "CUME_DIST", "DATALENGTH", "DATEADD", "DATEDIFF",
            "DATEDIFF_BIG", "DATEFROMPARTS", "DATENAME", "DATEPART", "DATETIME2FROMPARTS", "DATETIMEFROMPARTS", "DAY", "DB_ID",
            "DB_NAME", "DEGREES", "DENSE_RANK", "DIFFERENCE", "EOMONTH", "ERROR_LINE", "ERROR_MESSAGE", "ERROR_NUMBER",
            "ERROR_PROCEDURE", "ERROR_SEVERITY", "ERROR_STATE", "EXP", "FIRST_VALUE", "FLOOR", "FORMAT", "GETDATE", "GETUTCDATE",
            "GROUPING", "HASHBYTES", "IIF", "ISDATE", "ISJSON", "ISNULL", "ISNUMERIC", "JSON_MODIFY", "JSON_QUERY", "JSON_VALUE",
            "LAG", "LAST_VALUE", "LEAD", "LEN", "LOG", "LOG10", "LOWER", "LTRIM", "MAX", "MIN", "MONTH", "NCHAR", "NEWID", "NTILE",
            "OBJECT_ID", "OBJECT_NAME", "OPENJSON", "PARSE", "PATINDEX", "PERCENT_RANK", "PI", "POWER", "QUOTENAME", "RAND",
            "RANK", "REPLACE", "REPLICATE", "REVERSE", "ROUND", "ROW_NUMBER", "RTRIM", "SCHEMA_NAME", "SCOPE_IDENTITY", "SIGN",
            "SIN", "SOUNDEX", "SPACE", "SQRT", "SQUARE", "STDEV", "STR", "STRING_AGG", "STRING_SPLIT", "STUFF", "SUBSTRING", "SUM",
            "SUSER_SNAME", "SWITCHOFFSET", "SYSDATETIME", "SYSDATETIMEOFFSET", "SYSUTCDATETIME", "TAN", "TODATETIMEOFFSET",
            "TRANSLATE", "TRIM", "TRY_CAST", "TRY_PARSE", "UNICODE", "UPPER", "USER_NAME", "VAR", "YEAR",
        };

        public static bool IsDelimiter(char c) => c == ' ' || c == '\t' || c == '\n' || c == '(' || c == ')' || c == ',' || c == ';';

        /// <summary>游標前的單字要轉大寫時回傳其起點，否則 -1。</summary>
        /// <param name="lineBefore">游標所在行、游標之前的文字</param>
        /// <param name="nextChar">游標後的字元（行尾為 '\0'）</param>
        /// <param name="delimiter">剛打的字元（換行用 '\n'、Tab 用 '\t'）</param>
        public static int FindWord(string lineBefore, char nextChar, char delimiter, bool functions, out string upper)
        {
            upper = null;
            if (!IsDelimiter(delimiter) || SqlText.IsIdentifierChar(nextChar))
                return -1;
            int start = SqlText.FindWordStart(lineBefore);
            string word = lineBefore.Substring(start);
            if (word.Length == 0 || !char.IsLetter(word[0]))
                return -1;
            if (!Reserved.Contains(word) && !(functions && delimiter == '(' && Functions.Contains(word)))
                return -1;
            upper = word.ToUpperInvariant();
            if (upper == word)
                return -1;
            if (start > 0 && (lineBefore[start - 1] == '.' || lineBefore[start - 1] == '@' || lineBefore[start - 1] == '#'))
                return -1;
            return InQuotedName(lineBefore, start) ? -1 : start;
        }

        /// <summary>位置是否在同一行未關閉的 [ ] 或 " " 名稱中（字串內容略過）。</summary>
        private static bool InQuotedName(string line, int end)
        {
            char open = '\0';
            for (int i = 0; i < end; i++)
            {
                char c = line[i];
                if (open == '\0')
                {
                    if (c == '[' || c == '"' || c == '\'')
                        open = c;
                }
                else if (open == '[' ? c == ']' : c == open)
                {
                    open = '\0';
                }
            }
            return open == '[' || open == '"';
        }
    }
}
