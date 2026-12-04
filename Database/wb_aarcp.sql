-- 수납 (영수)
CREATE TABLE `wb_aarcp` (
  `RcpNo`      int NOT NULL         COMMENT '영수번호 (wb_nextval(''AARCP_SEQ''))',
  `RcpDate`    varchar(8) NOT NULL  COMMENT '수납일자',
  `PtNo`       varchar(8) NOT NULL  COMMENT '환자번호',
  `OrdDate`    varchar(8) NOT NULL  COMMENT '처방일자',
  `CalcAmt`    int DEFAULT NULL     COMMENT '총계산금액',
  `MinusAmt`   int DEFAULT NULL     COMMENT '감액금액',
  `CardAmt`    int DEFAULT NULL     COMMENT '카드금액',
  `CashAmt`    int DEFAULT NULL     COMMENT '현금금액',
  `OnlineAmt`  int DEFAULT NULL     COMMENT '계좌이체금액',
  `StsCls`     char(1) DEFAULT NULL COMMENT '상태 (0: 정상, 1: 취소/취소분)',
  `RegDate`    varchar(8) DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6) DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8) DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6) DEFAULT NULL COMMENT '수정시간'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='수납';
