# 个人健康指标追踪 App 需求与技术设计文档 (PRD & TDD)

## 1. 项目概述

本项目是一款个人健康指标记录与趋势追踪 App。用户可以自定义需要记录的健康指标（如血压、体重、尿蛋白等），记录每日数据，并通过图表直观查看趋势。部分指标需要支持正常范围校验和异常预警。

- **技术栈**：C# / .NET 11 / .NET MAUI
- **架构模式**：MVVM (使用 `CommunityToolkit.Mvvm`)
- **本地存储**：SQLite (使用 `ef-core`)
- **图表组件**：`LiveCharts2` (用于跨平台折线图展示)
- **UI 风格**：现代化、卡片式设计。

## 2. 核心业务模型设计 (Domain Models)

由于健康指标数据类型多样（单数值、双数值、阴/阳性），需采用组合/多态设计。

```csharp
// 1. 指标类型枚举
public enum MetricType
{
    SingleNumeric = 0,  // 单数值型 (如：体重 52kg, 肌酐 68.1)
    DualNumeric = 1,    // 双数值型 (如：血压 112/78)
    Boolean = 2         // 阴阳性 (如：尿蛋白定性 阴性/阳性)
}

// 2. 健康指标定义实体 (用户配置)
[Table("HealthMetrics")]
public class HealthMetric
{
    [PrimaryKey]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } // 如 "血压"、"24小时尿蛋白"
    public string Unit { get; set; } // 如 "mmHg"、"mg/24h"
    public MetricType Type { get; set; }
    
    // 正常参考范围 (用于展示正常区间与异常预警)
    public double? MinNormal { get; set; }
    public double? MaxNormal { get; set; }
    
    // 针对双数值（如血压），第二个值的正常范围
    public double? MinNormal2 { get; set; }
    public double? MaxNormal2 { get; set; }

    public string ColorHex { get; set; } // 指标主题色
}

// 3. 指标记录实体 (用户日常打卡数据)
[Table("MetricRecords")]
public class MetricRecord
{
    [PrimaryKey]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    [Indexed]
    public string MetricId { get; set; } // 外键关联 HealthMetric
    
    public DateTime RecordTime { get; set; }
    
    // 数值存储区
    public double? Value1 { get; set; } // 单数值 或 收缩压
    public double? Value2 { get; set; } // 舒张压
    
    // 布尔值存储区
    public bool? IsPositive { get; set; } // true: 阳性(+), false: 阴性(-)
    
    public string Note { get; set; }
}
```

## 3. 功能模块需求

### 3.1 指标管理模块 (Metrics Management)

- **新建指标**：

  - 输入项：指标名称（必填）、单位、指标类型（单选：单数值/双数值/阴阳性）。

  - 如果选择“数值型”或“双数值型”，需提供“正常范围最小值/最大值”输入框（选填）。

- **指标列表**：

  - 显示所有已创建的指标，支持编辑和删除。

### 3.2 数据记录模块 (Record Log)

- **动态表单渲染**：

  - 如果是 `SingleNumeric`：显示一个数字键盘输入框。

  - 如果是 `DualNumeric` (如血压)：显示两个输入框（如“收缩压”、“舒张压”）。

  - 如果是 `Boolean`：显示一个 Switch 开关 或 Segmented Control（阴性 / 阳性）。

- **时间选择**：默认当前时间，允许用户修改。

- **保存逻辑**：写入 `MetricRecord` 表。

### 3.3 详情与图表模块 (Detail & Charts) - 参考图1、图2

- **顶部最新数据展示**：

  - 突出显示最新一次的记录值（如血压 `112` / `78`）。

  - 如果数值超出正常范围，数字颜色变红。

- **趋势折线图 (`LiveCharts2`)**：

  - X轴：时间序列；Y轴：数值。

  - 如果是 `SingleNumeric`：绘制一条折线。

  - 如果是 `DualNumeric`：绘制两条折线（如紫色线代表收缩压，绿色线代表舒张压），需提供图例。

  - 图表需支持平滑曲线、触摸提示（Tooltip）。

- **历史记录列表**：

  - 按时间倒序排列的时间轴列表（Timeline 样式）。

  - 每项显示：日期、时间、记录值、以及“删除”按钮。

### 3.4 综合仪表盘模块 (Dashboard) - 参考图3

- **卡片式布局**：

  - 使用 `Grid` 或 `CollectionView` 网格布局（如两列）。

  - 每个卡片对应一个 `HealthMetric`。

- **卡片内容**：

  - 指标名称。

  - 最新一次的数据（如 `112` 收缩压 / `78` 舒张压）。

  - 单位。

  - **异常预警**：读取最新记录，若超过 `MaxNormal`，在数值旁显示红色向上箭头（↑）且数字标红；若低于 `MinNormal`，显示向下箭头（↓）并标红。

- **点击交互**：点击卡片跳转到 3.3 模块的详情图表页。
