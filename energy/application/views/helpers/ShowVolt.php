<?php

class Zend_View_Helper_ShowVolt extends Zend_View_Helper_Abstract
{
    public function showVolt($num)
    {
        if ($num==0) { return "-";}
        return number_format($num,0,'.',' ');
    }
}