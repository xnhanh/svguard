using Xunit;

// Ngôn ngữ hiển thị (Loc.English) là biến tĩnh: test đổi ngôn ngữ không được chạy song song với test khác.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
